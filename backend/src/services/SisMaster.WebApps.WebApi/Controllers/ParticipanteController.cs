using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApi.Core.Autorizacao;
using SisMaster.WebApi.Core.Controllers;
using SisMaster.WebApi.Core.Usuarios;
using SisMaster.WebApps.WebApi.Application.Services;
using SisMaster.WebApps.WebApi.Domain.Associacao;
using SisMaster.WebApps.WebApi.Domain.Participantes;
using SisMaster.WebApps.WebApi.Seguranca;

namespace SisMaster.WebApps.WebApi.Controllers;

/// <summary>
/// Rotas da conta do público (perfil Participante): ligar a conta ao cadastro e se inscrever. Só o próprio participante as usa; a equipe
/// (Administrador, Árbitro...) recebe 403. A conta e o e-mail vêm do token (confirmado no cadastro), nunca do corpo da requisição.
/// </summary>
[Route("api/participante")]
[Authorize(Policy = Politicas.Participante)]
public class ParticipanteController : MainController
{
    private readonly InscricaoDoParticipanteServico _servico;
    private readonly IAcessoDoUsuario _acesso;

    private readonly ParcelasDaMinhaContaServico _parcelas;
    private readonly CorrecaoDeDadosDaPessoaServico _correcoes;

    public ParticipanteController(InscricaoDoParticipanteServico servico, IAcessoDoUsuario acesso, ParcelasDaMinhaContaServico parcelas, CorrecaoDeDadosDaPessoaServico correcoes)
    {
        _servico = servico;
        _correcoes = correcoes;
        _parcelas = parcelas;
        _acesso = acesso;
    }

    private string? ContaId => _acesso.Id;
    private string? ContaEmail => User.FindFirst("email")?.Value ?? User.FindFirst(ClaimTypes.Email)?.Value;

    public sealed record PedidoDeCorrecaoRequest(CampoCorrigivel Campo, string? ValorNovo, string? Motivo);

    public sealed record VinculoRequest(string? Nome, string? Cpf, DateOnly Nascimento, Sexo Sexo, string? Telefone, string? Apelido = null, bool? TelefoneWhatsapp = null);

    public sealed record EnvioRequest(Guid TemporadaId, Guid CodigoDeEnvio, int? AlturaCm, int? PesoKg, string? Posicao, bool PossuiPlanoSaude,
        string? NomePlanoSaude, bool AceiteDados, bool AceiteImagem, string? VersaoTermos, List<Guid>? CategoriaIds,
        string? IndicadoPor = null, bool SoAssociacao = false, DadosComplementaresDaPessoa? Complementares = null, int? UltimoAnoBasquete = null);

    /// <summary>O que o formulário precisa: a temporada, o cadastro ligado (se houver), a última ficha e as categorias (com os pedidos já ativos).</summary>
    [HttpGet("temporadas/{temporadaId:guid}/inscricao/preparo")]
    public async Task<ActionResult> Preparo(Guid temporadaId, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        if (ContaEmail is not null) await _correcoes.SincronizarEmailAsync(ContaId, ContaEmail, ct);
        var r = await _servico.PrepararAsync(ContaId, temporadaId, RelogioLocal.Agora, ct);
        return r is null ? NotFound() : CustomResponse(r);
    }

    /// <summary>
    /// Liga a conta ao cadastro pelo CPF. Resultado "Vinculada" (com o cadastro para conferência), "Menor" (a diretoria inscreve) ou
    /// "Bloqueada" (o CPF pertence a outro cadastro: fale com a diretoria; nada do cadastro é revelado). Poucas tentativas por conta.
    /// </summary>
    [EnableRateLimiting("vinculo")]
    [HttpPost("vinculo")]
    public async Task<ActionResult> Vincular([FromBody] VinculoRequest corpo, CancellationToken ct)
    {
        if (ContaId is null || ContaEmail is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(corpo.Nome) || corpo.Nome.Trim().Length < 3)
        {
            AdicionarErro("Informe o nome completo.");
            return CustomResponse();
        }
        try
        {
            var r = await _servico.VincularAsync(ContaId, ContaEmail,
                new DadosDaPessoaDoSite(corpo.Nome, corpo.Cpf ?? string.Empty, corpo.Nascimento, corpo.Sexo, corpo.Telefone, corpo.Apelido, corpo.TelefoneWhatsapp), RelogioLocal.Hoje, ct);
            return CustomResponse(new
            {
                Situacao = r.Situacao.ToString(),
                Pessoa = r.Pessoa is null ? null : new
                {
                    r.Pessoa.Nome,
                    CpfMascarado = InscricaoDoParticipanteServico.Mascarar(r.Pessoa.Cpf.Numero),
                    Nascimento = r.Pessoa.Nascimento.ToString("yyyy-MM-dd"),
                    Sexo = r.Pessoa.Sexo.ToString(),
                    r.Pessoa.Telefone,
                    r.Pessoa.TelefoneWhatsapp,
                    r.Pessoa.Apelido
                }
            });
        }
        catch (DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    /// <summary>Os dados do cadastro e as autorizações dadas, da própria conta (I8).</summary>
    [HttpGet("conta")]
    public async Task<ActionResult> MinhaConta(CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        if (ContaEmail is not null) await _correcoes.SincronizarEmailAsync(ContaId, ContaEmail, ct);
        return CustomResponse(await _servico.MinhaContaAsync(ContaId, ct));
    }

    /// <summary>A pessoa altera os próprios dados de baixo risco (contato, apelido, endereço, emergência, saúde): vale na hora, com auditoria.</summary>
    [EnableRateLimiting("vinculo")]
    [HttpPut("meus-dados")]
    public async Task<ActionResult> AtualizarMeusDados([FromBody] MeusDadosRequest corpo, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        try { await _correcoes.AtualizarMeusDadosAsync(ContaId, corpo, ct); return CustomResponse(); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Pedidos de correção de nome, nascimento e sexo da própria conta (e a resposta da diretoria).</summary>
    [HttpGet("pedidos-de-correcao")]
    public async Task<ActionResult> MeusPedidos(CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        return CustomResponse(await _correcoes.ListarMeusPedidosAsync(ContaId, ct));
    }

    [EnableRateLimiting("vinculo")]
    [HttpPost("pedidos-de-correcao")]
    public async Task<ActionResult> PedirCorrecao([FromBody] PedidoDeCorrecaoRequest corpo, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        try { var p = await _correcoes.CriarPedidoAsync(ContaId, corpo.Campo, corpo.ValorNovo, corpo.Motivo, ct); return CustomResponse(new { p.Id }); }
        catch (DomainException ex) { AdicionarErro(ex.Message); return CustomResponse(); }
    }

    /// <summary>Cobrança, parcelas e comprovantes enviados das fichas da própria conta.</summary>
    [HttpGet("parcelas")]
    public async Task<ActionResult> MinhasParcelas(CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        return CustomResponse(await _parcelas.ListarAsync(ContaId, RelogioLocal.Hoje, ct));
    }

    /// <summary>A pessoa envia o comprovante de um pagamento. Fica "a conferir": não dá baixa; a diretoria registra o pagamento.</summary>
    [EnableRateLimiting("comprovante-pessoa")]
    [IdEh(Recurso.Inscricao)]
    [HttpPost("inscricoes/{id:guid}/comprovantes")]
    [RequestSizeLimit(ComprovanteDePagamento.TamanhoMaximo + 100 * 1024)]
    public async Task<ActionResult> EnviarComprovante(Guid id, IFormFile? arquivo, [FromForm] decimal? valor, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        if (arquivo is null || arquivo.Length == 0) { AdicionarErro("Escolha um arquivo"); return CustomResponse(); }
        if (arquivo.Length > ComprovanteDePagamento.TamanhoMaximo) { AdicionarErro("O comprovante deve ter até 5 MB"); return CustomResponse(); }
        try
        {
            using var memoria = new MemoryStream();
            await arquivo.CopyToAsync(memoria, ct);
            var e = await _parcelas.EnviarComprovanteAsync(ContaId, id, memoria.ToArray(), arquivo.FileName, valor, ct);
            return CustomResponse(new { e.Id, e.Nome });
        }
        catch (DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }

    /// <summary>As inscrições da própria conta (I6), da mais recente à mais antiga.</summary>
    [HttpGet("inscricoes")]
    public async Task<ActionResult> Minhas(CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        return CustomResponse(await _servico.ListarMinhasAsync(ContaId, ct));
    }

    /// <summary>O detalhe de uma inscrição da própria conta (I7). De outra conta: 404, igual a inexistente.</summary>
    [IdEh(Recurso.Inscricao)]
    [HttpGet("inscricoes/{id:guid}")]
    public async Task<ActionResult> Detalhe(Guid id, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        var r = await _servico.DetalharMinhaAsync(ContaId, id, ct);
        return r is null ? NotFound() : CustomResponse(r);
    }

    /// <summary>Envia a inscrição. Reenviar com o mesmo código de envio devolve a mesma inscrição, sem duplicar.</summary>
    [HttpPost("inscricoes")]
    public async Task<ActionResult> Enviar([FromBody] EnvioRequest corpo, CancellationToken ct)
    {
        if (ContaId is null) return Unauthorized();
        try
        {
            var i = await _servico.EnviarAsync(ContaId, corpo.TemporadaId, corpo.CodigoDeEnvio,
                new FichaDoSite(corpo.AlturaCm, corpo.PesoKg, corpo.Posicao, corpo.PossuiPlanoSaude, corpo.NomePlanoSaude, corpo.IndicadoPor, corpo.Complementares, corpo.UltimoAnoBasquete),
                corpo.AceiteDados, corpo.AceiteImagem, corpo.VersaoTermos ?? string.Empty, corpo.CategoriaIds ?? [], RelogioLocal.Agora, ct, corpo.SoAssociacao);
            return CustomResponse(new { i.Protocolo, EnviadaEm = i.DataEnvio, Categorias = i.Categorias.Count });
        }
        catch (DomainException ex)
        {
            AdicionarErro(ex.Message);
            return CustomResponse();
        }
    }
}
