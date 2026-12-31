using Microsoft.EntityFrameworkCore;
using SisMaster.Core.DomainObjects;
using SisMaster.WebApps.WebApi.Data;
using SisMaster.WebApps.WebApi.Domain.Auditoria;
using SisMaster.WebApps.WebApi.Domain.Participantes;

namespace SisMaster.WebApps.WebApi.Application.Services;

/// <summary>
/// Une dois cadastros da mesma pessoa (digitada duas vezes, ou conta do site criada com outro CPF): as fichas do cadastro duplicado passam
/// para o principal e o duplicado é apagado. Só o Administrador. Recusa quando haveria dois pedidos ativos na mesma categoria ou duas
/// contas diferentes. Nome, CPF e demais dados do principal nunca mudam. Fica na auditoria (CPFs mascarados).
/// </summary>
public class UniaoDeCadastros(IPessoaRepository pessoas, IInscricaoRepository inscricoes, IAuditoria auditoria, CampeonatoDbContext contexto)
{
    private static string Mascarar(string cpf) => cpf.Length == 11 ? $"***.{cpf[3..6]}.{cpf[6..9]}-**" : "***";

    public async Task UnirAsync(Guid principalId, string cpfDaDuplicada, CancellationToken ct)
    {
        var principal = await pessoas.ObterPorIdAsync(principalId, ct) ?? throw new DomainException("Cadastro não encontrado");
        var cpf = Cpf.RemoverFormatacao(cpfDaDuplicada ?? string.Empty);
        if (cpf.Length != 11) throw new DomainException("Informe o CPF completo do cadastro duplicado");
        var duplicada = await pessoas.ObterPorCpfAsync(cpf, ct) ?? throw new DomainException("Não há cadastro com esse CPF");
        if (duplicada.Id == principal.Id) throw new DomainException("O cadastro duplicado precisa ser outro, com CPF diferente do principal");
        if (duplicada.ContaId is not null && principal.ContaId is not null)
            throw new DomainException("Os dois cadastros estão ligados a contas do site diferentes. Resolva a conta antes de unir");

        var fichas = await inscricoes.ListarParaUniaoAsync(duplicada.Id, ct);
        foreach (var pedido in fichas.SelectMany(f => f.Categorias).Where(c => c.Ativa))
            if (await inscricoes.ExisteAtivaAsync(principal.Id, pedido.TemporadaCategoriaId, ct))
                throw new DomainException($"{principal.Nome} já tem um pedido ativo em uma das categorias do cadastro duplicado. Recuse ou desfaça um deles antes de unir");

        // Pedidos diretos de associação (sem ficha) do cadastro duplicado: passam para o principal; se os dois têm no mesmo período, só se une quando o da duplicada não tem pagamento nem está efetivado.
        var diretas = await contexto.AssociacoesDoPeriodo.Include(a => a.Pagamentos).Where(a => a.PessoaId == duplicada.Id && a.Direta).ToListAsync(ct);
        foreach (var d in diretas)
        {
            var daPrincipal = await contexto.AssociacoesDoPeriodo.AnyAsync(a => a.PessoaId == principal.Id && a.PeriodoId == d.PeriodoId, ct);
            if (!daPrincipal) d.ReatribuirPara(principal.Id);
            else if (d.Status == StatusDaAssociacao.Efetivada || d.Pagamentos.Count > 0)
                throw new DomainException($"Os dois cadastros têm associação no mesmo período e a do cadastro duplicado já foi paga. Resolva uma delas antes de unir");
            else contexto.AssociacoesDoPeriodo.Remove(d);
        }

        var conta = duplicada.DesligarConta();
        foreach (var ficha in fichas) ficha.ReatribuirPara(principal.Id);

        auditoria.Registrar("UniaoDeCadastros", "Pessoa", principal.Id,
            $"Cadastro de {duplicada.Nome} (CPF {Mascarar(duplicada.Cpf.Numero)}) unido a {principal.Nome} (CPF {Mascarar(principal.Cpf.Numero)}): {fichas.Count} ficha(s) passaram para o principal" +
            (conta is not null ? "; a conta do site passou para o principal" : string.Empty));

        // Em duas gravações para respeitar o índice único da conta: primeiro as fichas passam e a conta é solta, depois a conta chega ao principal.
        await inscricoes.UnitOfWork.Commit();
        if (conta is not null) principal.VincularConta(conta);
        // o vínculo que sobrou na pessoa duplicada (o das fichas já foi refeito) não pode barrar a exclusão
        contexto.Vinculos.RemoveRange(await contexto.Vinculos.Where(v => v.PessoaId == duplicada.Id).ToListAsync(ct));
        pessoas.Remover(duplicada);
        await pessoas.UnitOfWork.Commit();
    }
}
