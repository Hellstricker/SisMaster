using System.Reflection;
using Xunit;
using FluentAssertions;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Domain.Sumula;
using SisMaster.WebApps.WebApi.Domain.Sumula.Enums;

namespace SisMaster.WebApps.Tests.Domain;

public class SumulaTests
{
    private static Sumula Nova() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Águias", "#ff0000", Guid.NewGuid(), "Ursos", null);

    private static List<RelacionadoNovo> Relacao(int quantos, int titulares = 5, int primeiraCamisa = 1) =>
        Enumerable.Range(0, quantos)
            .Select(i => new RelacionadoNovo(Guid.NewGuid(), $"Atleta {i + 1}", (primeiraCamisa + i).ToString(), i < titulares))
            .ToList();

    private static void Completar(Sumula s, LadoTime lado, int quantos = 7)
    {
        var rel = Relacao(quantos);
        s.SalvarRelacao(lado, "Prof. Carlos", null, rel, rel[0].AtletaId);
    }

    [Fact]
    public void Nova_sumula_nasce_em_preparacao_com_os_dois_times_sem_relacao()
    {
        var s = Nova();

        s.Status.Should().Be(StatusSumula.EmPreparacao);
        s.Times.Should().HaveCount(2);
        s.TimeDoLado(LadoTime.Casa).Nome.Should().Be("Águias");
        s.TimeCasaId.Should().Be(s.TimeDoLado(LadoTime.Casa).Id);
        s.TimeDoLado(LadoTime.Casa).Jogadores.Should().BeEmpty();
    }

    [Fact]
    public void Salvar_relacao_substitui_a_anterior_e_define_o_capitao_entre_os_relacionados()
    {
        var s = Nova();
        var primeira = Relacao(8);
        s.SalvarRelacao(LadoTime.Casa, "Prof. Carlos", "Aux", primeira, primeira[2].AtletaId);

        var segunda = Relacao(6);
        var (removidos, adicionados) = s.SalvarRelacao(LadoTime.Casa, "Prof. Carlos", null, segunda, segunda[0].AtletaId);

        removidos.Should().HaveCount(8);
        adicionados.Should().HaveCount(6);
        var time = s.TimeDoLado(LadoTime.Casa);
        time.Jogadores.Should().HaveCount(6);
        time.CapitaoId.Should().Be(time.Jogadores.First(j => j.AtletaId == segunda[0].AtletaId).Id);
        time.AuxiliarTecnico.Should().BeNull();
    }

    [Fact]
    public void Mais_de_12_relacionados_e_recusado()
    {
        var s = Nova();

        var act = () => s.SalvarRelacao(LadoTime.Casa, "T", null, Relacao(13), null);

        act.Should().Throw<DomainException>().WithMessage("*12*");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("00")]
    [InlineData("7")]
    [InlineData("99")]
    public void Camisas_validas_sao_aceitas(string camisa)
    {
        var s = Nova();
        var rel = new List<RelacionadoNovo> { new(Guid.NewGuid(), "A", camisa, false) };

        var act = () => s.SalvarRelacao(LadoTime.Casa, "T", null, rel, null);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("")]
    [InlineData("100")]
    [InlineData("07")]
    [InlineData("-1")]
    [InlineData("A")]
    public void Camisas_invalidas_sao_recusadas(string camisa)
    {
        var s = Nova();
        var rel = new List<RelacionadoNovo> { new(Guid.NewGuid(), "A", camisa, false) };

        var act = () => s.SalvarRelacao(LadoTime.Casa, "T", null, rel, null);

        act.Should().Throw<DomainException>().WithMessage("*Camisa*");
    }

    [Fact]
    public void Camisa_repetida_na_equipe_e_recusada_mas_0_e_00_sao_diferentes()
    {
        var s = Nova();
        var repetida = new List<RelacionadoNovo> { new(Guid.NewGuid(), "A", "10", false), new(Guid.NewGuid(), "B", "10", false) };
        var zeros = new List<RelacionadoNovo> { new(Guid.NewGuid(), "A", "0", false), new(Guid.NewGuid(), "B", "00", false) };

        var act1 = () => s.SalvarRelacao(LadoTime.Casa, "T", null, repetida, null);
        var act2 = () => s.SalvarRelacao(LadoTime.Casa, "T", null, zeros, null);

        act1.Should().Throw<DomainException>().WithMessage("*repetida*");
        act2.Should().NotThrow();
    }

    [Fact]
    public void Mais_de_5_titulares_ou_capitao_fora_da_relacao_sao_recusados()
    {
        var s = Nova();

        var muitosTitulares = () => s.SalvarRelacao(LadoTime.Casa, "T", null, Relacao(8, titulares: 6), null);
        var capitaoDeFora = () => s.SalvarRelacao(LadoTime.Casa, "T", null, Relacao(8), Guid.NewGuid());

        muitosTitulares.Should().Throw<DomainException>().WithMessage("*titulares*");
        capitaoDeFora.Should().Throw<DomainException>().WithMessage("*capitão*");
    }

    [Fact]
    public void Atleta_relacionado_duas_vezes_e_recusado()
    {
        var s = Nova();
        var id = Guid.NewGuid();
        var rel = new List<RelacionadoNovo> { new(id, "A", "1", false), new(id, "A", "2", false) };

        var act = () => s.SalvarRelacao(LadoTime.Casa, "T", null, rel, null);

        act.Should().Throw<DomainException>().WithMessage("*duas vezes*");
    }

    [Fact]
    public void Pendencias_listam_o_que_falta_para_iniciar()
    {
        var s = Nova();
        s.SalvarRelacao(LadoTime.Casa, null, null, Relacao(3, titulares: 3), null);

        var pendencias = s.TimeDoLado(LadoTime.Casa).Pendencias();

        pendencias.Should().Contain(p => p.Contains("mínimo de 4"));
        pendencias.Should().Contain("definir o capitão");
        pendencias.Should().NotContain(p => p.Contains("técnico"));   // o técnico é opcional
    }

    [Fact]
    public void Iniciar_exige_as_duas_relacoes_completas_e_trava_a_relacao()
    {
        var s = Nova();
        Completar(s, LadoTime.Casa);

        var semVisitante = () => s.Iniciar();
        semVisitante.Should().Throw<DomainException>().WithMessage("*Ursos*");

        Completar(s, LadoTime.Visitante);
        s.Iniciar();

        s.Status.Should().Be(StatusSumula.EmAndamento);
        var alterar = () => s.SalvarRelacao(LadoTime.Casa, "T", null, Relacao(5), null);
        alterar.Should().Throw<DomainException>().WithMessage("*antes de a súmula ser iniciada*");
    }

    [Fact]
    public void Sem_iniciar_nao_ha_cronometro_nem_eventos()
    {
        var s = Nova();
        Completar(s, LadoTime.Casa);

        var cronometro = () => s.IniciarCronometro();
        var evento = () => s.RegistrarEvento(s.TimeDoLado(LadoTime.Casa).Jogadores.First().Id, TipoEvento.Ponto2, 10);

        cronometro.Should().Throw<DomainException>().WithMessage("*Inicie a súmula*");
        evento.Should().Throw<DomainException>().WithMessage("*Inicie a súmula*");
    }

    [Fact]
    public void Evento_de_jogador_nao_relacionado_e_recusado_e_o_placar_vai_para_o_time_do_jogador()
    {
        var s = Nova();
        Completar(s, LadoTime.Casa);
        Completar(s, LadoTime.Visitante);
        s.Iniciar();
        var jogadorCasa = s.TimeDoLado(LadoTime.Casa).Jogadores.First();
        var jogadorVisitante = s.TimeDoLado(LadoTime.Visitante).Jogadores.First();

        s.RegistrarEvento(jogadorCasa.Id, TipoEvento.Ponto3, 30);
        s.RegistrarEvento(jogadorVisitante.Id, TipoEvento.Ponto2, 45);
        var estranho = () => s.RegistrarEvento(Guid.NewGuid(), TipoEvento.Ponto2, 50);

        s.PlacarCasa.Should().Be(3);
        s.PlacarVisitante.Should().Be(2);
        estranho.Should().Throw<DomainException>().WithMessage("*não está relacionado*");

        s.DesfazerUltimoEvento();
        s.PlacarVisitante.Should().Be(0);
    }

    /// <summary>A casa abre 2 pontos de frente (no basquete não se encerra empatado).</summary>
    private static void Pontuar(Sumula s) =>
        s.RegistrarEvento(s.TimeDoLado(LadoTime.Casa).Jogadores.First().Id, TipoEvento.Ponto2, 100);

    [Fact]
    public void Encerrar_recusa_empate_e_antes_do_tempo_so_com_confirmacao()
    {
        var s = Iniciada();
        var empate = () => s.Encerrar(confirmarAntesDoTempo: true);
        empate.Should().Throw<DomainException>().WithMessage("*empatado*prorrogação*");

        Pontuar(s);
        s.AntesDoTempo.Should().BeTrue("o 1º período mal começou");
        var cedo = () => s.Encerrar();
        cedo.Should().Throw<DomainException>().WithMessage("*não chegou ao fim do tempo*");

        s.Encerrar(confirmarAntesDoTempo: true);
        s.Status.Should().Be(StatusSumula.Encerrada);
        var dePovo = () => s.Encerrar(true);
        dePovo.Should().Throw<DomainException>().WithMessage("*já foi encerrada*");
    }

    [Fact]
    public void Reabrir_so_encerrada_e_o_desfazer_de_evento_exige_reabrir()
    {
        var s = Iniciada();
        var naoEncerrada = () => s.Reabrir();
        naoEncerrada.Should().Throw<DomainException>().WithMessage("*não está encerrada*");

        Pontuar(s);
        s.Encerrar(confirmarAntesDoTempo: true);
        var desfazer = () => s.DesfazerUltimoEvento();
        desfazer.Should().Throw<DomainException>().WithMessage("*reabra para corrigir*");

        s.Reabrir();
        s.Status.Should().Be(StatusSumula.EmAndamento);
        s.DesfazerUltimoEvento();
        s.PlacarCasa.Should().Be(0);
    }

    [Fact]
    public void Encerrar_so_depois_de_iniciada()
    {
        var s = Nova();

        var act = () => s.Encerrar();

        act.Should().Throw<DomainException>().WithMessage("*não foi iniciada*");
    }
    private static Sumula Iniciada(int relacionados = 8)
    {
        var s = Nova();
        Completar(s, LadoTime.Casa, relacionados);
        Completar(s, LadoTime.Visitante, relacionados);
        s.Iniciar();
        return s;
    }

    private static List<Jogador> Casa(Sumula s) => s.TimeDoLado(LadoTime.Casa).Jogadores.ToList();

    [Fact]
    public void Quadra_comeca_com_os_titulares_e_muda_so_por_substituicao()
    {
        var s = Iniciada();
        var j = Casa(s);

        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().BeEquivalentTo(j.Take(5).Select(x => x.Id));
        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 600);

        var quadra = s.QuadraDo(s.TimeDoLado(LadoTime.Casa));
        quadra.Should().Contain(j[6].Id).And.NotContain(j[0].Id).And.HaveCount(5);
    }

    [Fact]
    public void Substituicao_antes_do_relogio_correr_vale_como_inicio_do_periodo()
    {
        var s = Iniciada();
        var j = Casa(s);

        s.RelogioNoInicio.Should().BeTrue();
        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 600).NoInicio.Should().BeTrue();

        s.IniciarCronometro();
        s.RelogioNoInicio.Should().BeFalse();
        s.RegistrarSubstituicao(j[1].Id, j[7].Id, 540).NoInicio.Should().BeFalse();
    }

    [Fact]
    public void Substituicao_so_entre_quem_esta_em_quadra_e_quem_esta_no_banco_do_mesmo_time()
    {
        var s = Iniciada();
        var j = Casa(s);
        var visitante = s.TimeDoLado(LadoTime.Visitante).Jogadores.First();

        var sai_do_banco = () => s.RegistrarSubstituicao(j[6].Id, j[7].Id, 600);
        var entra_quem_ja_joga = () => s.RegistrarSubstituicao(j[0].Id, j[1].Id, 600);
        var outro_time = () => s.RegistrarSubstituicao(j[0].Id, visitante.Id, 600);

        sai_do_banco.Should().Throw<DomainException>().WithMessage("*não está em quadra*");
        entra_quem_ja_joga.Should().Throw<DomainException>().WithMessage("*já está em quadra*");
        outro_time.Should().Throw<DomainException>().WithMessage("*mesmo time*");
    }

    [Fact]
    public void Substituicao_exige_sumula_em_andamento_ou_intervalo()
    {
        var preparada = Nova();
        Completar(preparada, LadoTime.Casa);
        var j = Casa(preparada);

        var act = () => preparada.RegistrarSubstituicao(j[0].Id, j[6].Id, 600);

        act.Should().Throw<DomainException>().WithMessage("*em andamento ou no intervalo*");
    }

    [Fact]
    public void Desfazer_remove_a_ultima_substituicao_e_devolve_a_quadra()
    {
        var s = Iniciada();
        var j = Casa(s);
        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 600);
        s.RegistrarSubstituicao(j[1].Id, j[7].Id, 600);

        s.DesfazerUltimaSubstituicao().JogadorEntraId.Should().Be(j[7].Id);

        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().Contain(j[1].Id).And.Contain(j[6].Id);
        s.Substituicoes.Should().HaveCount(1);
    }

    [Fact]
    public void Periodos_encerrados_acompanham_o_andamento_e_nunca_passam_de_4()
    {
        var s = Iniciada();
        s.PeriodosNormaisEncerrados.Should().Be(0);   // 1º em andamento

        s.AvancarPeriodo();
        s.PeriodosNormaisEncerrados.Should().Be(1);   // intervalo antes do 2º
        s.AvancarPeriodo(); s.AvancarPeriodo();
        s.AvancarPeriodo();                           // prorrogação
        s.PeriodosNormaisEncerrados.Should().Be(4);

        Pontuar(s);
        s.Encerrar(confirmarAntesDoTempo: true);
        s.PeriodosNormaisEncerrados.Should().Be(4);
    }

    [Fact]
    public void Encerrar_no_quarto_periodo_conta_os_4_periodos()
    {
        var s = Iniciada();
        s.AvancarPeriodo(); s.AvancarPeriodo(); s.AvancarPeriodo(); // 4º em andamento

        Pontuar(s);
        s.Encerrar(confirmarAntesDoTempo: true);

        s.PeriodosNormaisEncerrados.Should().Be(4);
    }
    // ---------- mínimo de 4 e atletas acrescentados depois do início ----------

    private static void CompletarComTitulares(Sumula s, LadoTime lado, int quantos)
    {
        var rel = Relacao(quantos, titulares: Math.Min(5, quantos));
        s.SalvarRelacao(lado, null, null, rel, rel[0].AtletaId);
    }

    [Fact]
    public void Com_4_relacionados_todos_titulares_a_sumula_pode_ser_iniciada()
    {
        var s = Nova();
        CompletarComTitulares(s, LadoTime.Casa, 4);
        CompletarComTitulares(s, LadoTime.Visitante, 4);

        s.Iniciar();

        s.Status.Should().Be(StatusSumula.EmAndamento);
        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().HaveCount(4);
    }

    [Fact]
    public void Com_3_relacionados_nao_inicia_e_com_4_exige_que_todos_sejam_titulares()
    {
        var s = Nova();
        s.SalvarRelacao(LadoTime.Casa, null, null, Relacao(3, titulares: 3), null);
        s.TimeDoLado(LadoTime.Casa).Pendencias().Should().Contain(p => p.Contains("mínimo de 4"));

        var quatro = Relacao(4, titulares: 3);
        s.SalvarRelacao(LadoTime.Casa, null, null, quatro, quatro[0].AtletaId);
        s.TimeDoLado(LadoTime.Casa).Pendencias().Should().ContainSingle().Which.Should().Contain("4 relacionados como titulares");
    }

    [Fact]
    public void Com_5_ou_mais_continuam_exigindo_exatamente_5_titulares()
    {
        var s = Nova();
        var rel = Relacao(8, titulares: 4);
        s.SalvarRelacao(LadoTime.Casa, null, null, rel, rel[0].AtletaId);

        s.TimeDoLado(LadoTime.Casa).Pendencias().Should().ContainSingle().Which.Should().Contain("exatamente 5 titulares");
    }

    private static Sumula IniciadaCom4()
    {
        var s = Nova();
        CompletarComTitulares(s, LadoTime.Casa, 4);
        CompletarComTitulares(s, LadoTime.Visitante, 4);
        s.Iniciar();
        return s;
    }

    [Fact]
    public void Atleta_acrescentado_depois_do_inicio_entra_no_banco_com_o_periodo_de_chegada()
    {
        var s = IniciadaCom4();

        var j = s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "Atrasado", "77", true));

        j.Titular.Should().BeFalse();                       // sempre entra no banco
        j.ChegouNoPeriodo.Should().Be(1);
        j.ChegouNoInicio.Should().BeTrue();                 // relógio ainda parado
        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().NotContain(j.Id);
        s.TimeDoLado(LadoTime.Casa).Jogadores.Should().HaveCount(5);
    }

    [Fact]
    public void Acrescentar_so_depois_de_iniciada_e_antes_de_encerrada()
    {
        var antes = Nova();
        CompletarComTitulares(antes, LadoTime.Casa, 4);
        var cedo = () => antes.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "A", "20", false));
        cedo.Should().Throw<DomainException>().WithMessage("*em preparação*");

        var s = IniciadaCom4();
        Pontuar(s);
        s.Encerrar(confirmarAntesDoTempo: true);
        var tarde = () => s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "A", "20", false));
        tarde.Should().Throw<DomainException>().WithMessage("*encerrada*");
    }

    [Fact]
    public void Acrescentar_respeita_camisa_unica_atleta_unico_e_maximo_de_12()
    {
        var s = IniciadaCom4();
        var casa = Casa(s);

        var camisaRepetida = () => s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "X", casa[0].Numero, false));
        var camisaInvalida = () => s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "X", "100", false));
        var atletaRepetido = () => s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(casa[0].AtletaId, "X", "55", false));
        camisaRepetida.Should().Throw<DomainException>().WithMessage("*em uso*");
        camisaInvalida.Should().Throw<DomainException>().WithMessage("*Camisa inválida*");
        atletaRepetido.Should().Throw<DomainException>().WithMessage("*já está relacionado*");

        for (var n = 0; n < 8; n++)
            s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), $"Extra {n}", $"{20 + n}", false));
        var vigesimo = () => s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "Demais", "60", false));
        vigesimo.Should().Throw<DomainException>().WithMessage("*No máximo 12*");
    }

    [Fact]
    public void Quadra_incompleta_aceita_entrada_sem_saida_e_quadra_completa_nao()
    {
        var s = IniciadaCom4();
        var atrasado = s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "Atrasado", "77", false));

        s.RegistrarSubstituicao(null, atrasado.Id, 600);

        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().HaveCount(5).And.Contain(atrasado.Id);

        var outro = s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "Outro", "78", false));
        var completa = () => s.RegistrarSubstituicao(null, outro.Id, 600);
        completa.Should().Throw<DomainException>().WithMessage("*quadra está completa*");
    }

    [Fact]
    public void Rodizio_de_quem_chegou_depois_ignora_os_periodos_em_que_ainda_nao_estava()
    {
        var s = IniciadaCom4();
        s.AvancarPeriodo();                                  // 1º encerrado; intervalo antes do 2º
        s.AvancarPeriodo();                                  // 2º encerrado; intervalo antes do 3º
        var atrasado = s.AcrescentarJogador(LadoTime.Casa, new RelacionadoNovo(Guid.NewGuid(), "Atrasado", "77", false));
        s.AvancarPeriodo();                                  // 3º encerrado

        var rodizio = s.RodizioDo(s.TimeDoLado(LadoTime.Casa)).Single(r => r.JogadorId == atrasado.Id);

        rodizio.Periodos.Should().Equal(EstadoPeriodo.Ausente, EstadoPeriodo.Ausente, EstadoPeriodo.Fora);
    }

    // ---------- A4: faltas, bloqueio na 5ª, id do evento ----------

    [Fact]
    public void Quinta_falta_bloqueia_novos_lancamentos_do_jogador_e_desfazer_devolve()
    {
        var s = Iniciada();
        var j = Casa(s)[0];
        for (var i = 0; i < 5; i++) s.RegistrarEvento(j.Id, i % 2 == 0 ? TipoEvento.FaltaPessoal : TipoEvento.FaltaTecnica, 500);

        s.FaltasDoJogador(j.Id).Should().Be(5);
        var ponto = () => s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 400);
        var falta = () => s.RegistrarEvento(j.Id, TipoEvento.FaltaPessoal, 400);
        ponto.Should().Throw<DomainException>().WithMessage("*5 faltas*");
        falta.Should().Throw<DomainException>().WithMessage("*5 faltas*");

        s.DesfazerUltimoEvento();
        s.FaltasDoJogador(j.Id).Should().Be(4);
        s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 400);
    }

    [Fact]
    public void Jogador_com_5_faltas_nao_entra_em_quadra_mas_pode_sair()
    {
        var s = Iniciada();
        var j = Casa(s);
        for (var i = 0; i < 5; i++) s.RegistrarEvento(j[6].Id, TipoEvento.FaltaTecnica, 500, noIntervalo: true);   // do banco, no intervalo (conta ao jogador), com 5 faltas
        for (var i = 0; i < 5; i++) s.RegistrarEvento(j[0].Id, TipoEvento.FaltaPessoal, 500);   // em quadra, com 5 faltas

        var entra = () => s.RegistrarSubstituicao(j[1].Id, j[6].Id, 500);
        entra.Should().Throw<DomainException>().WithMessage("*não pode entrar*");

        s.RegistrarSubstituicao(j[0].Id, j[7].Id, 500);   // quem tem 5 faltas pode sair
        s.QuadraDo(s.TimeDoLado(LadoTime.Casa)).Should().NotContain(j[0].Id);
    }

    [Fact]
    public void Faltas_de_equipe_zeram_a_cada_periodo_e_a_prorrogacao_continua_a_contagem_do_quarto()
    {
        var s = Iniciada();
        var casa = Casa(s);
        s.RegistrarEvento(casa[0].Id, TipoEvento.FaltaPessoal, 500);
        s.RegistrarEvento(casa[1].Id, TipoEvento.FaltaTecnica, 400);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(2);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Visitante).Should().Be(0);

        s.AvancarPeriodo();                                     // 2º período: zera
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(0);
        s.RegistrarEvento(casa[2].Id, TipoEvento.FaltaPessoal, 500);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(1);

        s.AvancarPeriodo(); s.AvancarPeriodo();                 // 4º
        s.RegistrarEvento(casa[3].Id, TipoEvento.FaltaPessoal, 300);
        s.RegistrarEvento(casa[4].Id, TipoEvento.FaltaPessoal, 200);
        s.AvancarPeriodo();                                     // prorrogação continua o 4º
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(2);
        s.RegistrarEvento(casa[5].Id, TipoEvento.FaltaTecnica, 100, noIntervalo: true);   // do banco, no intervalo: conta ao jogador e à equipe
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(3);
    }

    // ---------- assistência e rebote ligados ao lance de origem ----------

    private static List<Jogador> Visitante(Sumula s) => s.TimeDoLado(LadoTime.Visitante).Jogadores.ToList();

    [Fact]
    public void Assistencia_fica_ligada_a_cesta_de_outro_jogador_do_mesmo_time()
    {
        var s = Iniciada();
        var c = Casa(s);
        var cesta = s.RegistrarEvento(c[0].Id, TipoEvento.Ponto3, 500);

        var assist = s.RegistrarEvento(c[1].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: cesta.Id);

        assist.EventoRelacionadoId.Should().Be(cesta.Id);
    }

    [Fact]
    public void Assistencia_recusa_o_proprio_autor_o_outro_time_o_que_nao_e_cesta_e_a_segunda_assistencia()
    {
        var s = Iniciada();
        var c = Casa(s); var v = Visitante(s);
        var cesta = s.RegistrarEvento(c[0].Id, TipoEvento.Ponto2, 500);
        var livre = s.RegistrarEvento(c[0].Id, TipoEvento.LanceLivre, 480);

        ((Action)(() => s.RegistrarEvento(c[0].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: cesta.Id))).Should().Throw<DomainException>().WithMessage("*outro jogador*");
        ((Action)(() => s.RegistrarEvento(v[0].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: cesta.Id))).Should().Throw<DomainException>().WithMessage("*mesmo time*");
        ((Action)(() => s.RegistrarEvento(c[1].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: livre.Id))).Should().Throw<DomainException>().WithMessage("*cesta de campo*");
        ((Action)(() => s.RegistrarEvento(c[1].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: Guid.NewGuid()))).Should().Throw<DomainException>().WithMessage("*não foi encontrado*");

        s.RegistrarEvento(c[1].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: cesta.Id);
        ((Action)(() => s.RegistrarEvento(c[2].Id, TipoEvento.Assistencia, 500, eventoRelacionadoId: cesta.Id))).Should().Throw<DomainException>().WithMessage("*já tem assistência*");
    }

    [Fact]
    public void Rebote_fica_ligado_ao_arremesso_errado_ofensivo_do_time_de_quem_errou_defensivo_do_adversario()
    {
        var s = Iniciada();
        var c = Casa(s); var v = Visitante(s);
        var erro = s.RegistrarEvento(c[0].Id, TipoEvento.Erro3, 500);

        ((Action)(() => s.RegistrarEvento(v[0].Id, TipoEvento.ReboteOfensivo, 500, eventoRelacionadoId: erro.Id))).Should().Throw<DomainException>().WithMessage("*time de quem errou*");
        ((Action)(() => s.RegistrarEvento(c[1].Id, TipoEvento.ReboteDefensivo, 500, eventoRelacionadoId: erro.Id))).Should().Throw<DomainException>().WithMessage("*adversário*");

        var reb = s.RegistrarEvento(v[0].Id, TipoEvento.ReboteDefensivo, 500, eventoRelacionadoId: erro.Id);
        reb.EventoRelacionadoId.Should().Be(erro.Id);
        ((Action)(() => s.RegistrarEvento(v[1].Id, TipoEvento.ReboteDefensivo, 500, eventoRelacionadoId: erro.Id))).Should().Throw<DomainException>().WithMessage("*já tem rebote*");
        ((Action)(() => s.RegistrarEvento(c[1].Id, TipoEvento.Roubada, 500, eventoRelacionadoId: erro.Id))).Should().Throw<DomainException>().WithMessage("*Só assistência e rebote*");
    }

    // ---------- tempo em quadra e +/- ----------

    [Fact]
    public void Tempo_em_quadra_e_saldo_saem_das_substituicoes_e_dos_pontos()
    {
        var s = Iniciada();
        var c = Casa(s); var v = Visitante(s);
        s.RegistrarEvento(c[0].Id, TipoEvento.Ponto2, 590);        // aos 0:10: casa +2 (todos de quadra)
        s.RegistrarSubstituicao(c[0].Id, c[6].Id, 300);            // aos 5:00: c0 sai, c6 entra
        s.RegistrarEvento(c[1].Id, TipoEvento.Ponto3, 200);        // aos 6:40: casa +3 (sem c0)
        s.RegistrarEvento(v[0].Id, TipoEvento.Ponto2, 100);        // aos 8:20: visitante +2
        s.AvancarPeriodo();                                        // fim do 1º período = 10:00

        var casa = s.EstatisticasDeQuadra(s.TimeDoLado(LadoTime.Casa));
        var visit = s.EstatisticasDeQuadra(s.TimeDoLado(LadoTime.Visitante));

        casa[c[0].Id].Should().Be((300, 2));      // 5 min em quadra, só o primeiro ponto
        casa[c[6].Id].Should().Be((300, 1));      // +3 −2
        casa[c[1].Id].Should().Be((600, 3));      // +2 +3 −2
        casa[c[7].Id].Should().Be((0, 0));        // não jogou
        visit[v[0].Id].Should().Be((600, -3));    // −2 −3 +2
    }

    // ---------- quem está no banco não joga ----------

    [Theory]
    [InlineData(TipoEvento.Ponto2)]
    [InlineData(TipoEvento.LanceLivre)]
    [InlineData(TipoEvento.ReboteDefensivo)]
    [InlineData(TipoEvento.Assistencia)]
    [InlineData(TipoEvento.FaltaPessoal)]
    [InlineData(TipoEvento.FaltaAntiDesportiva)]
    public void Jogador_do_banco_nao_aceita_lancamento_de_jogo(TipoEvento tipo)
    {
        var s = Iniciada();
        var banco = Casa(s)[6];

        var lancar = () => s.RegistrarEvento(banco.Id, tipo, 500);

        lancar.Should().Throw<DomainException>().WithMessage("*está no banco*");
        s.Eventos.Should().BeEmpty();
    }

    [Fact]
    public void Tecnica_de_quem_esta_no_banco_durante_o_jogo_vai_ao_treinador_e_nao_conta()
    {
        var s = Iniciada();
        var banco = Casa(s)[6];

        var ev = s.RegistrarEvento(banco.Id, TipoEvento.FaltaTecnica, 500);

        ev.ContraTreinador.Should().BeTrue();
        s.FaltasDoJogador(banco.Id).Should().Be(0);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(0);
        s.FaltasCasa.Should().Be(0);
        s.FaltasDoBanco(s.TimeDoLado(LadoTime.Casa)).Should().Be((1, 0));
    }

    [Fact]
    public void Tecnica_de_quem_esta_no_banco_no_intervalo_conta_ao_jogador_e_a_equipe()
    {
        var s = Iniciada();
        var banco = Casa(s)[6];

        var ev = s.RegistrarEvento(banco.Id, TipoEvento.FaltaTecnica, 500, noIntervalo: true);

        ev.ContraTreinador.Should().BeFalse();
        s.FaltasDoJogador(banco.Id).Should().Be(1);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(1);
        s.FaltasDoBanco(s.TimeDoLado(LadoTime.Casa)).Should().Be((0, 0));
    }

    [Fact]
    public void Tecnica_de_quem_esta_em_quadra_conta_mesmo_com_o_intervalo_marcado()
    {
        var s = Iniciada();
        var j = Casa(s)[0];

        s.RegistrarEvento(j.Id, TipoEvento.FaltaTecnica, 500).ContraTreinador.Should().BeFalse();
        s.RegistrarEvento(j.Id, TipoEvento.FaltaTecnica, 400, noIntervalo: true).ContraTreinador.Should().BeFalse();
        s.FaltasDoJogador(j.Id).Should().Be(2);
    }

    [Fact]
    public void Tecnica_de_quem_ja_tem_5_faltas_vai_ao_treinador_mas_o_resto_continua_recusado()
    {
        var s = Iniciada();
        var j = Casa(s)[0];
        for (var i = 0; i < 5; i++) s.RegistrarEvento(j.Id, TipoEvento.FaltaPessoal, 500);

        var ev = s.RegistrarEvento(j.Id, TipoEvento.FaltaTecnica, 400);

        ev.ContraTreinador.Should().BeTrue();
        s.FaltasDoJogador(j.Id).Should().Be(5);
        s.FaltasDoBanco(s.TimeDoLado(LadoTime.Casa)).Tecnicas.Should().Be(1);
        var ponto = () => s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 300);
        ponto.Should().Throw<DomainException>().WithMessage("*5 faltas*");
    }

    [Fact]
    public void Desqualificante_em_quadra_exclui_conta_para_a_equipe_e_impede_a_entrada_e_o_resto()
    {
        var s = Iniciada();
        var j = Casa(s);

        var ev = s.RegistrarEvento(j[0].Id, TipoEvento.FaltaDesqualificante, 500);

        ev.ContraTreinador.Should().BeFalse();
        s.Desqualificado(j[0].Id).Should().BeTrue();
        s.ForaDoJogo(j[0].Id).Should().BeTrue();
        s.FaltasDoJogador(j[0].Id).Should().Be(1);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(1);
        var ponto = () => s.RegistrarEvento(j[0].Id, TipoEvento.Ponto2, 400);
        ponto.Should().Throw<DomainException>().WithMessage("*desqualificado*");

        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 400);   // quem foi desqualificado pode sair
        var volta = () => s.RegistrarSubstituicao(j[1].Id, j[0].Id, 300);
        volta.Should().Throw<DomainException>().WithMessage("*desqualificado*não pode entrar*");
    }

    [Fact]
    public void Desqualificante_de_quem_esta_no_banco_vai_ao_treinador_e_o_jogador_nao_entra()
    {
        var s = Iniciada();
        var j = Casa(s);

        var ev = s.RegistrarEvento(j[6].Id, TipoEvento.FaltaDesqualificante, 500);

        ev.ContraTreinador.Should().BeTrue();
        s.Desqualificado(j[6].Id).Should().BeTrue();
        s.FaltasDoJogador(j[6].Id).Should().Be(0);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(0);
        s.FaltasDoBanco(s.TimeDoLado(LadoTime.Casa)).Should().Be((0, 1));
        var entra = () => s.RegistrarSubstituicao(j[0].Id, j[6].Id, 400);
        entra.Should().Throw<DomainException>().WithMessage("*desqualificado*");
    }

    [Fact]
    public void Desfazer_a_falta_do_treinador_nao_mexe_nas_faltas_da_equipe()
    {
        var s = Iniciada();
        var j = Casa(s);
        s.RegistrarEvento(j[0].Id, TipoEvento.FaltaPessoal, 500);
        s.RegistrarEvento(j[6].Id, TipoEvento.FaltaTecnica, 400);   // contra o treinador

        s.DesfazerUltimoEvento();

        s.FaltasCasa.Should().Be(1);
        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(1);
    }

    [Fact]
    public void Quem_entra_por_substituicao_passa_a_aceitar_lancamentos_e_quem_sai_deixa_de_aceitar()
    {
        var s = Iniciada();
        var j = Casa(s);
        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 400);

        s.RegistrarEvento(j[6].Id, TipoEvento.Ponto2, 380);
        var saiu = () => s.RegistrarEvento(j[0].Id, TipoEvento.Ponto2, 380);

        saiu.Should().Throw<DomainException>().WithMessage("*está no banco*");
    }

    [Fact]
    public void Lance_guardado_sem_rede_vale_pela_quadra_do_momento_em_que_foi_tocado()
    {
        var s = Iniciada();
        var j = Casa(s);
        s.RegistrarSubstituicao(j[0].Id, j[6].Id, 400);   // j[0] saiu aos 6:40

        // o toque foi aos 8:20 (antes da troca) e só chegou agora
        s.RegistrarEvento(j[0].Id, TipoEvento.Ponto2, 500);
        // o jogador que entrou depois não pode ter pontuado antes de entrar... mas já está em quadra agora: vale (troca lançada com atraso)
        s.RegistrarEvento(j[6].Id, TipoEvento.Ponto2, 450);

        s.Eventos.Should().HaveCount(2);
    }

    [Fact]
    public void Faltas_de_equipe_exibidas_nunca_passam_de_5_mas_a_contagem_real_continua()
    {
        var s = Iniciada();
        var casa = Casa(s);
        for (var i = 0; i < 7; i++) s.RegistrarEvento(casa[i % 4].Id, TipoEvento.FaltaPessoal, 500);   // 4 jogadores, nenhum chega a 5

        s.FaltasDeEquipeNoPeriodo(LadoTime.Casa).Should().Be(7);
        s.FaltasDeEquipeParaExibir(LadoTime.Casa).Should().Be(5);
    }

    [Fact]
    public void Evento_com_o_mesmo_id_nao_duplica_na_lista_e_o_periodo_do_toque_e_gravado()
    {
        var s = Iniciada();
        var j = Casa(s)[0];
        s.AvancarPeriodo();   // 2º período

        var id = Guid.NewGuid();
        var ev = s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 123, id, Periodo.Primeiro);

        ev.Id.Should().Be(id);
        ev.Periodo.Should().Be(Periodo.Primeiro);
        ev.TempoJogoSegundos.Should().Be(123);
        var futuro = () => s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 100, null, Periodo.Terceiro);
        futuro.Should().Throw<DomainException>().WithMessage("*Período do evento inválido*");
    }

    // ---------- shot clock x fim de período ----------

    /// <summary>Recua "CronometroIniciadoEm" para simular que já correu um tempo real, sem esperar de verdade.</summary>
    private static void SimularTempoDecorrido(Sumula s, int segundos)
    {
        typeof(EstadoDaMesa).GetProperty(nameof(EstadoDaMesa.CronometroIniciadoEm))!
            .SetValue(s.Mesa, DateTime.UtcNow.AddSeconds(-segundos));
    }

    [Fact]
    public void Resetar_shot_clock_nao_liga_se_o_periodo_acaba_antes()
    {
        var s = Iniciada();
        s.IniciarCronometro(); // 600s no relógio, shot clock liga normalmente (600 >= 24)
        s.Mesa.ShotClockAtivo.Should().BeTrue();

        SimularTempoDecorrido(s, 598); // sobram ~2s de jogo
        s.ResetarShotClock(24);

        s.Mesa.ShotClockAtivo.Should().BeFalse("o período acaba antes dos 24s: o shot clock não vale mais");
        s.Mesa.ShotClockSegundosRestantes.Should().Be(24, "o valor fica guardado, só não conta regressivamente");
    }

    [Fact]
    public void Resetar_shot_clock_liga_normalmente_quando_ha_tempo_de_sobra()
    {
        var s = Iniciada();
        s.IniciarCronometro();

        SimularTempoDecorrido(s, 60); // sobram 540s: muito mais que 24
        s.ResetarShotClock(24);

        s.Mesa.ShotClockAtivo.Should().BeTrue();
    }

    [Fact]
    public void Retomar_o_cronometro_com_pouco_tempo_nao_religa_o_shot_clock()
    {
        var s = Iniciada();
        s.IniciarCronometro();
        SimularTempoDecorrido(s, 597); // sobram ~3s
        s.PausarCronometro(); // guarda CronometroSegundosRestantes ~3, desliga o shot clock

        s.IniciarCronometro(); // retoma com ~3s restantes; o shot clock guardado é 24

        s.Mesa.ShotClockAtivo.Should().BeFalse("3s de jogo não comportam um shot clock de 24s");
    }

    [Fact]
    public void Sumula_nasce_com_a_duracao_do_quarto_da_temporada()
    {
        var s = new Sumula(Guid.NewGuid(), Guid.NewGuid(), "A", null, Guid.NewGuid(), "B", null, duracaoDoQuartoMinutos: 7, duracaoDaProrrogacaoMinutos: 3);
        s.Mesa.CronometroSegundosRestantes.Should().Be(420);
        s.DuracaoDoPeriodoAtualSegundos.Should().Be(420);
    }

    [Fact]
    public void Ajustar_relogio_so_com_relogio_parado_e_dentro_da_duracao()
    {
        var s = Iniciada();
        s.IniciarCronometro();
        s.Invoking(x => x.AjustarRelogio(500, 24)).Should().Throw<DomainException>().WithMessage("*Pause*");
        s.PausarCronometro();
        s.Invoking(x => x.AjustarRelogio(601, 24)).Should().Throw<DomainException>();
        s.Invoking(x => x.AjustarRelogio(300, 25)).Should().Throw<DomainException>();
        s.AjustarRelogio(351.4, 12);
        s.Mesa.CronometroSegundosRestantes.Should().Be(351.4);
        s.Mesa.ShotClockSegundosRestantes.Should().Be(12);
    }

    [Fact]
    public void Ajustar_relogio_nao_volta_alem_da_acao_mais_recente_do_periodo()
    {
        var s = Iniciada();
        var j = Casa(s)[0];
        s.RegistrarEvento(j.Id, TipoEvento.Ponto2, 351);

        s.Invoking(x => x.AjustarRelogio(352, 24)).Should().Throw<DomainException>().WithMessage("*5:51*");
        s.Invoking(x => x.AjustarRelogio(351.4, 24)).Should().Throw<DomainException>();
        s.AjustarRelogio(351, 24);
        s.AjustarRelogio(340, 24);
        s.Mesa.CronometroSegundosRestantes.Should().Be(340);
    }

    private static Sumula IniciadaComCoringaNaCasa(out Jogador coringa)
    {
        var s = Nova();
        var rel = Relacao(8);
        rel[2] = rel[2] with { Coringa = true };
        s.SalvarRelacao(LadoTime.Casa, "Prof. Carlos", null, rel, rel[0].AtletaId);
        Completar(s, LadoTime.Visitante, 8);
        s.Iniciar();
        coringa = s.TimeDoLado(LadoTime.Casa).Jogadores.Single(j => j.Coringa);
        return s;
    }

    [Fact]
    public void Cesta_de_campo_do_coringa_vale_mais_um_no_placar_e_nas_estatisticas()
    {
        var s = IniciadaComCoringaNaCasa(out var coringa);

        var dois = s.RegistrarEvento(coringa.Id, TipoEvento.Ponto2, 500);
        dois.PontosGerados.Should().Be(3);
        dois.BonusDoCoringa.Should().Be(1);
        var tres = s.RegistrarEvento(coringa.Id, TipoEvento.Ponto3, 480);
        tres.PontosGerados.Should().Be(4);
        s.PlacarCasa.Should().Be(7);
    }

    [Fact]
    public void Lance_livre_do_coringa_e_cesta_de_quem_nao_e_coringa_nao_ganham_bonus()
    {
        var s = IniciadaComCoringaNaCasa(out var coringa);
        var outro = s.TimeDoLado(LadoTime.Casa).Jogadores.First(j => !j.Coringa);

        s.RegistrarEvento(coringa.Id, TipoEvento.LanceLivre, 500).BonusDoCoringa.Should().Be(0);
        s.RegistrarEvento(outro.Id, TipoEvento.Ponto2, 490).BonusDoCoringa.Should().Be(0);
        s.PlacarCasa.Should().Be(3);
    }

    [Fact]
    public void Desfazer_a_cesta_do_coringa_tira_o_bonus_junto()
    {
        var s = IniciadaComCoringaNaCasa(out var coringa);
        s.RegistrarEvento(coringa.Id, TipoEvento.Ponto3, 500);
        s.PlacarCasa.Should().Be(4);

        s.DesfazerUltimoEvento();

        s.PlacarCasa.Should().Be(0);
    }

    [Fact]
    public void So_um_coringa_por_equipe_e_nao_da_para_trocar_depois_de_iniciar()
    {
        var s = Nova();
        var rel = Relacao(8);
        rel[1] = rel[1] with { Coringa = true };
        rel[2] = rel[2] with { Coringa = true };
        s.Invoking(x => x.SalvarRelacao(LadoTime.Casa, null, null, rel, rel[0].AtletaId)).Should().Throw<DomainException>().WithMessage("*coringa*");

        var iniciada = IniciadaComCoringaNaCasa(out _);
        var rel2 = Relacao(8);
        iniciada.Invoking(x => x.SalvarRelacao(LadoTime.Casa, null, null, rel2, rel2[0].AtletaId)).Should().Throw<DomainException>();
    }

    [Fact]
    public void Alternar_posse_nao_mexe_no_shot_clock()
    {
        var s = Iniciada();
        s.IniciarCronometro();
        var ini = DateTime.UtcNow.AddSeconds(-10);
        typeof(EstadoDaMesa).GetProperty(nameof(EstadoDaMesa.ShotClockIniciadoEm))!.SetValue(s.Mesa, ini);
        var posseAntes = s.Mesa.PosseCasa;

        s.AlternarPosse();

        s.Mesa.PosseCasa.Should().Be(!posseAntes);
        s.Mesa.ShotClockIniciadoEm.Should().Be(ini, "trocar a posse não reinicia o shot clock");
        s.Mesa.ShotClockAtivo.Should().BeTrue();
    }

    [Fact]
    public void Pausar_guarda_os_decimos_do_cronometro_e_do_shot_clock()
    {
        var s = Iniciada();
        s.IniciarCronometro();
        var ini = DateTime.UtcNow.AddSeconds(-20.6);
        typeof(EstadoDaMesa).GetProperty(nameof(EstadoDaMesa.CronometroIniciadoEm))!.SetValue(s.Mesa, ini);
        typeof(EstadoDaMesa).GetProperty(nameof(EstadoDaMesa.ShotClockIniciadoEm))!.SetValue(s.Mesa, ini);

        s.PausarCronometro();

        s.Mesa.CronometroSegundosRestantes.Should().BeApproximately(579.4, 0.2, "a pausa não arredonda para cima");
        s.Mesa.ShotClockSegundosRestantes.Should().BeApproximately(3.4, 0.2, "o shot clock parado mostra o mesmo décimo que mostrava rodando");
    }
}
