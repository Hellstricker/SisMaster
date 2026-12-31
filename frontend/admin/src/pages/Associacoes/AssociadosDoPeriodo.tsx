import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type AssociacaoDoPeriodo, type FichaParaConverter, type QuadroDoPeriodo, converterFichasSoAssociacao, previsaoDaConversaoSoAssociacao, aprovarAssociacao, cancelarLinkDaAssociacao, gerarLinkDaAssociacao, criarPedidoDeAssociacao, desfazerAprovacaoDaAssociacao, estornarPagamentoDaAssociacao,
  listarAssociacoesDoPeriodo, obterQuadroDoPeriodo, reabrirAssociacao, recusarAssociacao, registrarPagamentoDaAssociacao,
} from '../../api/periodos';
import { formatarData, formatarMoeda, aplicarMascaraCpf } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

/** Quadro associativo do período: quem é associado nele (cada pessoa uma vez), desde quando e por onde se associou. */
export default function AssociadosDoPeriodo() {
  const { id, periodoId } = useParams<{ id: string; periodoId: string }>();
  const navigate = useNavigate();
  const [quadro, setQuadro] = useState<QuadroDoPeriodo | null>(null);
  const [erro, setErro] = useState('');
  const [busca, setBusca] = useState('');
  const [pedidos, setPedidos] = useState<AssociacaoDoPeriodo[]>([]);
  const [aviso, setAviso] = useState('');
  const [formAberto, setFormAberto] = useState(false);
  const [antigas, setAntigas] = useState<FichaParaConverter[]>([]);
  const [novo, setNovo] = useState({ nome: '', cpf: '', nascimento: '', sexo: 'Masculino' as 'Masculino' | 'Feminino', email: '', telefone: '', lgpd: false });

  const carregar = () => {
    if (!id || !periodoId) return;
    obterQuadroDoPeriodo(id, periodoId).then(setQuadro).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
    listarAssociacoesDoPeriodo(id, periodoId).then(r => setPedidos(r.associacoes.filter(a => a.direta))).catch(() => setPedidos([]));
    // só o Administrador vê o aviso das fichas "só associação" antigas (a consulta é negada para os demais)
    previsaoDaConversaoSoAssociacao(id, periodoId).then(r => setAntigas(r.fichas)).catch(() => setAntigas([]));
  };
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(carregar, [id, periodoId]);

  const agir = async (acao: () => Promise<void>) => {
    setAviso('');
    try { await acao(); carregar(); } catch (e) { setAviso(e instanceof Error ? e.message : 'Não foi possível concluir.'); }
  };
  const hoje = () => new Date().toISOString().slice(0, 10);
  const SITUACAO: Record<AssociacaoDoPeriodo['status'], string> = { Pendente: 'Pendente', AguardandoPagamento: 'Aguardando pagamento', Efetivada: 'Associado(a)', Recusada: 'Recusada' };

  const linhas = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    const digitos = busca.replace(/\D/g, '');
    return (quadro?.associados ?? []).filter(a => termo === '' || a.nome.toLowerCase().includes(termo) || (digitos !== '' && a.cpf.includes(digitos)));
  }, [quadro, busca]);

  if (erro) return <div className={base.page}><p className={base.erroGlobal} role="alert">{erro}</p></div>;
  if (!quadro) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;
  const p = quadro.periodo;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/periodos`)}>‹ Períodos</button>
      </p>
      <h1 className={base.titulo}>Associados · {p.nome}</h1>
      <p className={base.sub}>
        {formatarData(p.inicio)} a {formatarData(p.fim)} · anuidade {p.anuidade == null ? 'não definida' : formatarMoeda(p.anuidade)}.
        Quem participa de um campeonato de associados fica associado no período inteiro, e cada pessoa aparece uma vez, por mais campeonatos que dispute.
      </p>
      <div className={base.toolbar}>
        <input className={base.input} style={{ maxWidth: 320 }} placeholder="Buscar por nome ou CPF" value={busca} onChange={e => setBusca(e.target.value)} aria-label="Buscar associado" />
        <span className={base.chip}><b>{quadro.associados.length}</b> associado{quadro.associados.length === 1 ? '' : 's'}</span>
      </div>
      {linhas.length === 0 ? (
        <div className={base.vazio}>{quadro.associados.length === 0 ? 'Ninguém se associou neste período ainda.' : 'Nenhum associado encontrado.'}</div>
      ) : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
                <th>Nome</th><th>CPF</th><th>Situação</th><th>Associado desde</th><th>Primeiro período</th><th>Campeonatos</th><th style={{ textAlign: 'right' }}>Pago</th>
              </tr>
            </thead>
            <tbody>
              {linhas.map(a => (
                <tr key={a.pessoaId} style={{ borderTop: '1px solid var(--border)' }}>
                  <td><b>{a.nome}</b></td>
                  <td>{aplicarMascaraCpf(a.cpf)}</td>
                  <td>{a.renovou ? 'Renovou' : 'Novo'}</td>
                  <td>{a.desde ? formatarData(a.desde) : '—'}</td>
                  <td>{a.primeiroPeriodo}</td>
                  <td>{a.origem}</td>
                  <td style={{ textAlign: 'right' }}>{formatarMoeda(a.pago)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      {antigas.length > 0 && (
        <section className={base.card} data-testid="fichas-so-associacao-antigas">
          <b>{antigas.length} ficha{antigas.length === 1 ? '' : 's'} “só associação” antiga{antigas.length === 1 ? '' : 's'} neste período</b>
          <p className={base.sub}>
            Esse tipo de ficha saiu do sistema: o pedido de associação agora fica aqui, em Pedidos de associação. Converter leva situação, motivo de recusa e pagamentos de anuidade para o pedido novo, cancela links de pagamento ainda abertos e apaga a ficha antiga (a auditoria guarda nome, protocolo e valor pago). Faça o backup antes.
          </p>
          <ul style={{ fontSize: 13, margin: '0 0 8px', paddingLeft: 18 }}>
            {antigas.map(f => (
              <li key={f.inscricaoId}>
                {f.nome}{f.protocolo ? ` (protocolo ${f.protocolo})` : ''} · {f.situacao} · anuidade paga {formatarMoeda(f.pagoDeAnuidade)}
                {f.linksAbertos > 0 ? ` · ${f.linksAbertos} link(s) aberto(s) serão cancelados` : ''}
                {f.impedimento ? <b> · não será convertida: {f.impedimento}</b> : null}
              </li>
            ))}
          </ul>
          <button className={base.btnPrimary} onClick={() => agir(async () => {
            if (!window.confirm(`Converter ${antigas.filter(f => !f.impedimento).length} ficha(s) e apagar as fichas antigas? Esta ação não pode ser desfeita (só pelo backup).`)) return;
            const r = await converterFichasSoAssociacao(id!, periodoId!);
            setAviso(`${r.convertidas} ficha(s) convertida(s)${r.naoConvertidas.length > 0 ? `; ${r.naoConvertidas.length} não pôde(ram) ser convertida(s): veja a lista` : ''}.`);
          })}>Converter fichas antigas</button>
        </section>
      )}
      <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>Pedidos de associação</h2>
      <p className={base.sub}>
        Quem pede só a associação, sem participar de campeonato. A diretoria aprova, a pessoa paga a anuidade e fica associada. Quem se inscreve em campeonato de associados segue pela ficha da inscrição.
      </p>
      {aviso && <p className={base.erroGlobal} role="alert">{aviso}</p>}
      <div className={base.toolbar}>
        <button className={base.btnSecondary} onClick={() => setFormAberto(v => !v)}>{formAberto ? 'Fechar' : 'Novo pedido'}</button>
      </div>
      {formAberto && (
        <section className={base.card} data-testid="novo-pedido-associacao">
          <div style={{ display: 'grid', gap: 8, gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))' }}>
            <input className={base.input} placeholder="Nome completo" value={novo.nome} onChange={e => setNovo({ ...novo, nome: e.target.value })} aria-label="Nome do pedido" />
            <input className={base.input} placeholder="CPF" value={novo.cpf} onChange={e => setNovo({ ...novo, cpf: aplicarMascaraCpf(e.target.value) })} aria-label="CPF do pedido" />
            <input className={base.input} placeholder="Nascimento (AAAA-MM-DD)" value={novo.nascimento} onChange={e => setNovo({ ...novo, nascimento: e.target.value })} aria-label="Nascimento do pedido" />
            <select className={base.select} value={novo.sexo} onChange={e => setNovo({ ...novo, sexo: e.target.value as 'Masculino' | 'Feminino' })} aria-label="Sexo do pedido">
              <option value="Masculino">Masculino</option><option value="Feminino">Feminino</option>
            </select>
            <input className={base.input} placeholder="E-mail" value={novo.email} onChange={e => setNovo({ ...novo, email: e.target.value })} aria-label="E-mail do pedido" />
            <input className={base.input} placeholder="Telefone" value={novo.telefone} onChange={e => setNovo({ ...novo, telefone: e.target.value })} aria-label="Telefone do pedido" />
          </div>
          <label style={{ display: 'block', margin: '8px 0', fontSize: 13 }}>
            <input type="checkbox" checked={novo.lgpd} onChange={e => setNovo({ ...novo, lgpd: e.target.checked })} /> A pessoa autorizou o tratamento dos dados pessoais para a associação
          </label>
          <button className={base.btnPrimary} onClick={() => agir(async () => {
            await criarPedidoDeAssociacao(id!, periodoId!, { nome: novo.nome, cpf: novo.cpf, nascimento: novo.nascimento, sexo: novo.sexo, email: novo.email, telefone: novo.telefone, telefoneWhatsapp: false, consentimentoLgpd: novo.lgpd });
            setFormAberto(false);
            setNovo({ nome: '', cpf: '', nascimento: '', sexo: 'Masculino', email: '', telefone: '', lgpd: false });
          })}>Cadastrar pedido</button>
        </section>
      )}
      {pedidos.length === 0 ? (
        <div className={base.vazio}>Nenhum pedido de associação sem campeonato neste período.</div>
      ) : (
        <section className={base.card} style={{ overflowX: 'auto' }} data-testid="pedidos-de-associacao">
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th>Nome</th><th>CPF</th><th>Situação</th><th style={{ textAlign: 'right' }}>Pago</th><th>Ações</th></tr>
            </thead>
            <tbody>
              {pedidos.map(a => (
                <tr key={a.id} style={{ borderTop: '1px solid var(--border)' }}>
                  <td><b>{a.nome}</b></td>
                  <td>{aplicarMascaraCpf(a.cpf)}</td>
                  <td>{SITUACAO[a.status]}{a.status === 'Recusada' && a.motivoRecusa ? ` — ${a.motivoRecusa}` : ''}</td>
                  <td style={{ textAlign: 'right' }}>{formatarMoeda(a.pago)}</td>
                  <td style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                    {a.status === 'Pendente' && <>
                      <button className={base.btnPrimary} onClick={() => agir(() => aprovarAssociacao(id!, periodoId!, a.id))}>Aprovar</button>
                      <button className={base.btnSecondary} onClick={() => { const m = window.prompt('Motivo da recusa:'); if (m) void agir(() => recusarAssociacao(id!, periodoId!, a.id, m)); }}>Recusar</button>
                    </>}
                    {a.status === 'AguardandoPagamento' && <>
                      {a.link ? (
                        <>
                          <button className={base.btnSecondary} onClick={() => { void navigator.clipboard.writeText(a.link!.url); setAviso(`Link copiado (vale até ${formatarData(a.link!.expiraEm)}).`); }}>Copiar link</button>
                          <button className={base.btnSecondary} onClick={() => agir(() => cancelarLinkDaAssociacao(id!, periodoId!, a.id, a.link!.id))}>Cancelar link</button>
                        </>
                      ) : a.podeGerarLink && (
                        <button className={base.btnSecondary} onClick={() => agir(async () => { await gerarLinkDaAssociacao(id!, periodoId!, a.id); })}>Gerar link</button>
                      )}
                      <button className={base.btnPrimary} onClick={() => agir(() => registrarPagamentoDaAssociacao(id!, periodoId!, a.id, hoje()))}>Registrar pagamento</button>
                      <button className={base.btnSecondary} onClick={() => { const m = window.prompt('Motivo para desfazer a aprovação:'); if (m) void agir(() => desfazerAprovacaoDaAssociacao(id!, periodoId!, a.id, m)); }}>Desfazer aprovação</button>
                    </>}
                    {a.status === 'Efetivada' && a.pagamentos.filter(p => p.ativo).map(p => (
                      <button key={p.id} className={base.btnSecondary} onClick={() => { const m = window.prompt('Motivo do estorno:'); if (m) void agir(() => estornarPagamentoDaAssociacao(id!, periodoId!, a.id, p.id, m)); }}>
                        Estornar {formatarMoeda(p.valor)}
                      </button>
                    ))}
                    {a.status === 'Recusada' && <button className={base.btnSecondary} onClick={() => agir(() => reabrirAssociacao(id!, periodoId!, a.id))}>Reabrir</button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      {quadro.aRenovar && quadro.aRenovar.pessoas.length > 0 && (
        <>
          <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>A renovar</h2>
          <p className={base.sub}>
            Eram associados em {quadro.aRenovar.periodoAnterior} e ainda não estão neste período. A pessoa se associa ao participar de um campeonato de associados do período.
          </p>
          <section className={base.card} style={{ overflowX: 'auto' }} data-testid="a-renovar">
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
              <thead>
                <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th>Nome</th><th>CPF</th><th>E-mail</th><th>Telefone</th></tr>
              </thead>
              <tbody>
                {quadro.aRenovar.pessoas.map(a => (
                  <tr key={a.pessoaId} style={{ borderTop: '1px solid var(--border)' }}>
                    <td><b>{a.nome}</b></td><td>{aplicarMascaraCpf(a.cpf)}</td><td>{a.email ?? '—'}</td><td>{a.telefone ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        </>
      )}
    </div>
  );
}
