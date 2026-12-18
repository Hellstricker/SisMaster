import { useCallback, useEffect, useMemo, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import { listarAssociacoes, type Associacao } from '../../api/associacoes';
import { listarUsuarios, type UsuarioResumo } from '../../api/usuarios';
import {
  listarAuditoria, listarChamadas, listarErros, obterChamada, rotuloDaAcao,
  type ChamadaDePagamento, type DetalheDaChamada, type GrupoDeErro, type ListaDeAuditoria, type ListaDeChamadas, type ListaDeErros, type RegistroDeAuditoria,
} from '../../api/logs';
import base from '../Fases/Fases.module.css';

const PERIODOS: { valor: string; rotulo: string; horas: number }[] = [
  { valor: '24h', rotulo: 'Últimas 24 horas', horas: 24 },
  { valor: '7d', rotulo: 'Últimos 7 dias', horas: 24 * 7 },
  { valor: '30d', rotulo: 'Últimos 30 dias', horas: 24 * 30 },
  { valor: '90d', rotulo: 'Últimos 90 dias', horas: 24 * 90 },
];
const cel: React.CSSProperties = { padding: '8px 10px', borderTop: '1px solid var(--border)', verticalAlign: 'top' };
const filtros: React.CSSProperties = { display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'flex-end', marginBottom: 12 };

const desde = (horas: number) => new Date(Date.now() - horas * 3600_000).toISOString();
const quando = (iso: string) => new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
const quandoComAno = (iso: string) => new Date(iso).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'medium' });

/** Logs do sistema (só leitura): erros do servidor (gestão) e auditoria das ações sensíveis (só o Administrador). */
export default function Logs() {
  const { usuario } = useAuth();
  const ehAdmin = usuario?.perfil === 'Administrador';
  const [aba, setAba] = useState<'erros' | 'chamadas' | 'auditoria'>('erros');
  const [contErros, setContErros] = useState<number | null>(null);

  return (
    <div className={base.page}>
      <h1 className={base.titulo}>Logs</h1>
      <p className={base.sub}>
        Acompanhe o que deu errado no sistema{ehAdmin ? ' e o que foi feito nas ações sensíveis' : ''}. Só leitura: nada aqui pode ser alterado nem apagado pela tela.
      </p>
      <p className={base.info} style={{ marginBottom: 12 }}>
        {ehAdmin
          ? 'Você vê todas as associações. Erros sem associação conhecida (falhas gerais do servidor) aparecem só para o Administrador.'
          : 'Você vê apenas os erros da sua associação.'}{' '}
        Dados pessoais (CPF, e-mail, telefone) e segredos (chaves, senhas, tokens) nunca são gravados no log de erros.
      </p>
      <div className={base.tabs} role="tablist" style={{ marginBottom: 12 }}>
        <button role="tab" aria-selected={aba === 'erros'} className={`${base.tab} ${aba === 'erros' ? base.tabAtiva : ''}`} onClick={() => setAba('erros')}>
          Erros do sistema{contErros ? <span className={base.chip} style={{ marginLeft: 6, background: 'var(--pill-inactive-bg, #fee2e2)', color: 'var(--pill-inactive-text, #b91c1c)' }}>{contErros}</span> : null}
        </button>
        <button role="tab" aria-selected={aba === 'chamadas'} className={`${base.tab} ${aba === 'chamadas' ? base.tabAtiva : ''}`} onClick={() => setAba('chamadas')}>
          Chamadas de pagamento
        </button>
        {ehAdmin && (
          <button role="tab" aria-selected={aba === 'auditoria'} className={`${base.tab} ${aba === 'auditoria' ? base.tabAtiva : ''}`} onClick={() => setAba('auditoria')}>
            Auditoria
          </button>
        )}
      </div>
      <div hidden={aba !== 'erros'}><ErrosDoSistema ehAdmin={ehAdmin} aoContar={setContErros} /></div>
      {aba === 'chamadas' && <ChamadasDePagamento ehAdmin={ehAdmin} />}
      {ehAdmin && aba === 'auditoria' && <Auditoria />}
    </div>
  );
}

// ---------------------------------------------------------------- chamadas de pagamento

const duracao = (ms: number) => (ms >= 1000 ? `${(ms / 1000).toFixed(1).replace('.', ',')} s` : `${ms} ms`);
const estiloDoStatus = (c: Pick<ChamadaDePagamento, 'statusHttp' | 'sucesso'>): React.CSSProperties =>
  c.sucesso ? { background: '#dcfce7', color: '#15803d' }
    : c.statusHttp && c.statusHttp < 500 ? { background: '#fef3c7', color: '#b45309' }
    : { background: '#fee2e2', color: '#b91c1c' };
const rotuloDoStatus = (c: Pick<ChamadaDePagamento, 'statusHttp'>) => (c.statusHttp ? String(c.statusHttp) : 'Sem resposta');
const bloco: React.CSSProperties = { background: '#0b1220', color: '#e2e8f0', borderRadius: 8, padding: '10px 12px', fontSize: 12, whiteSpace: 'pre-wrap', wordBreak: 'break-word', margin: '6px 0 12px' };

/** Cada conversa do sistema com a Rede ou a Stone: endereço, o que foi enviado e o que o provedor respondeu (sem segredos). */
function ChamadasDePagamento({ ehAdmin }: { ehAdmin: boolean }) {
  const inicial = { periodo: '24h', provedor: '', resultado: '', operacao: '', associacaoId: '', busca: '' };
  const [campos, setCampos] = useState(inicial);
  const [aplicado, setAplicado] = useState(inicial);
  const [dados, setDados] = useState<ListaDeChamadas | null>(null);
  const [erro, setErro] = useState('');
  const [associacoes, setAssociacoes] = useState<Associacao[]>([]);
  const [aberto, setAberto] = useState<ChamadaDePagamento | null>(null);
  const [detalhe, setDetalhe] = useState<DetalheDaChamada | null>(null);
  const [erroDoDetalhe, setErroDoDetalhe] = useState('');

  useEffect(() => { listarAssociacoes().then(setAssociacoes).catch(() => setAssociacoes([])); }, []);
  useEffect(() => {
    const horas = PERIODOS.find(p => p.valor === aplicado.periodo)?.horas ?? 24;
    setErro('');
    listarChamadas({ de: desde(horas), provedor: aplicado.provedor, resultado: aplicado.resultado, operacao: aplicado.operacao, associacaoId: aplicado.associacaoId, busca: aplicado.busca })
      .then(setDados).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, [aplicado]);

  const abrir = (c: ChamadaDePagamento) => {
    setAberto(c); setDetalhe(null); setErroDoDetalhe('');
    obterChamada(c.id).then(setDetalhe).catch(e => setErroDoDetalhe(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  };
  const muda = (k: keyof typeof inicial) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => setCampos(c => ({ ...c, [k]: e.target.value }));

  return (
    <section aria-label="Chamadas de pagamento">
      <p className={base.info} style={{ marginBottom: 10 }}>
        Cada conversa do sistema com a Rede ou a Stone (pedir token, criar, consultar e cancelar link) fica gravada com o endereço, o que foi enviado e o que o provedor respondeu.
        Client Secret, token, Authorization e dados pessoais são trocados por *** antes de gravar.
        {!ehAdmin && ' Você vê apenas as chamadas da sua associação.'}
      </p>
      <form style={filtros} onSubmit={e => { e.preventDefault(); setAplicado(campos); }}>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-per">Período</label>
          <select id="c-per" className={base.select} value={campos.periodo} onChange={muda('periodo')}>{PERIODOS.map(p => <option key={p.valor} value={p.valor}>{p.rotulo}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-prov">Provedor</label>
          <select id="c-prov" className={base.select} value={campos.provedor} onChange={muda('provedor')}><option value="">Todos</option>{(dados?.provedores ?? []).map(p => <option key={p}>{p}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-res">Resultado</label>
          <select id="c-res" className={base.select} value={campos.resultado} onChange={muda('resultado')}><option value="">Todos</option><option value="sucesso">Sucesso (2xx)</option><option value="falha">Falha (4xx, 5xx ou sem resposta)</option></select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-op">Operação</label>
          <select id="c-op" className={base.select} value={campos.operacao} onChange={muda('operacao')}><option value="">Todas</option>{(dados?.operacoes ?? []).map(o => <option key={o}>{o}</option>)}</select></div>
        {(ehAdmin || associacoes.length > 1) && (
          <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-assoc">Associação</label>
            <select id="c-assoc" className={base.select} value={campos.associacaoId} onChange={muda('associacaoId')}><option value="">Todas</option>{associacoes.map(a => <option key={a.id} value={a.id}>{a.nome}</option>)}</select></div>
        )}
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="c-busca">Buscar no endereço ou no texto</label>
          <input id="c-busca" className={base.input} value={campos.busca} onChange={muda('busca')} placeholder="ex.: /v1/create, explicit deny" /></div>
        <button type="submit" className={base.btnPrimary}>Filtrar</button>
        <button type="button" className={base.btnSecondary} onClick={() => { setCampos(inicial); setAplicado(inicial); }}>Limpar</button>
      </form>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      {!dados && !erro && <p className={base.info}>Carregando...</p>}
      {dados && (dados.itens.length === 0 ? <div className={base.vazio} data-testid="sem-chamadas">Nenhuma chamada com esses filtros.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13, minWidth: 900 }} data-testid="tabela-chamadas">
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
              <th style={{ padding: '6px 10px' }}>Quando</th><th>Provedor</th><th>Operação</th><th>Endereço chamado</th><th>Status</th><th>Tempo</th><th>Associação</th>
            </tr></thead>
            <tbody>
              {dados.itens.map(c => (
                <tr key={c.id} style={{ cursor: 'pointer' }} onClick={() => abrir(c)} tabIndex={0} onKeyDown={e => { if (e.key === 'Enter') abrir(c); }} data-testid="linha-chamada">
                  <td style={cel}>{quandoComAno(c.em)}</td>
                  <td style={cel}>{c.provedor}</td>
                  <td style={cel}>{c.operacao}</td>
                  <td style={{ ...cel, wordBreak: 'break-all' }}><b>{c.metodo}</b> {c.url}</td>
                  <td style={cel}><span className={base.status} style={estiloDoStatus(c)}>{rotuloDoStatus(c)}</span></td>
                  <td style={cel}>{duracao(c.duracaoEmMs)}</td>
                  <td style={cel}>{c.associacao ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ))}
      {dados && (
        <p className={base.info} style={{ marginTop: 10 }}>
          {dados.total} chamada(s){dados.total > dados.mostrando ? ` (mostrando as ${dados.mostrando} mais recentes)` : ''}. Uma linha por chamada, sem agrupar.
          Guardadas por {dados.retencao} dias ({dados.retencaoDasFalhas} dias as que falharam) e depois apagadas sozinhas. Clique numa linha para ver a requisição e a resposta.
        </p>
      )}

      {aberto && (
        <div className={base.overlay} onClick={e => { if (e.target === e.currentTarget) setAberto(null); }} role="dialog" aria-modal="true" aria-label="Detalhe da chamada">
          <div className={base.modal} style={{ maxWidth: 720 }}>
            <div className={base.modalTitulo}>{aberto.operacao} — {aberto.provedor}</div>
            <div className={base.chips}>
              <span className={base.status} style={estiloDoStatus(aberto)}>{rotuloDoStatus(aberto)}</span>
              <span className={base.chip}>{duracao(aberto.duracaoEmMs)}</span>
              {aberto.associacao && <span className={base.chip}>{aberto.associacao}</span>}
            </div>
            <p className={base.modalTexto} style={{ wordBreak: 'break-all' }}>{quandoComAno(aberto.em)} · <b>{aberto.metodo}</b> {aberto.url}</p>
            {erroDoDetalhe && <p className={base.erroGlobal} role="alert">{erroDoDetalhe}</p>}
            {!detalhe && !erroDoDetalhe && <p className={base.info}>Carregando...</p>}
            {detalhe && (<>
              <b style={{ fontSize: 13 }}>O que o sistema enviou</b>
              <pre style={bloco} data-testid="chamada-requisicao">{detalhe.requisicao}</pre>
              <b style={{ fontSize: 13 }}>O que o provedor respondeu</b>
              <pre style={bloco} data-testid="chamada-resposta">{detalhe.resposta}</pre>
              <p className={base.modalTexto}>Segredos e dados pessoais já foram trocados por *** antes de gravar. Para o suporte do provedor, copie o endereço, o horário e a resposta.</p>
            </>)}
            <div className={base.modalFooter}><button className={base.btnSecondary} onClick={() => setAberto(null)}>Fechar</button></div>
          </div>
        </div>
      )}
    </section>
  );
}

// ---------------------------------------------------------------- erros

function ErrosDoSistema({ ehAdmin, aoContar }: { ehAdmin: boolean; aoContar: (n: number) => void }) {
  const [periodo, setPeriodo] = useState('24h');
  const [gravidade, setGravidade] = useState('');
  const [origem, setOrigem] = useState('');
  const [associacaoId, setAssociacaoId] = useState('');
  const [busca, setBusca] = useState('');
  const [aplicado, setAplicado] = useState({ periodo: '24h', gravidade: '', origem: '', associacaoId: '', busca: '' });
  const [dados, setDados] = useState<ListaDeErros | null>(null);
  const [erro, setErro] = useState('');
  const [associacoes, setAssociacoes] = useState<Associacao[]>([]);
  const [aberto, setAberto] = useState<GrupoDeErro | null>(null);

  useEffect(() => { listarAssociacoes().then(setAssociacoes).catch(() => setAssociacoes([])); }, []);

  const carregar = useCallback(() => {
    const horas = PERIODOS.find(p => p.valor === aplicado.periodo)?.horas ?? 24;
    setErro('');
    listarErros({ de: desde(horas), gravidade: aplicado.gravidade, origem: aplicado.origem, associacaoId: aplicado.associacaoId, busca: aplicado.busca })
      .then(d => { setDados(d); if (aplicado.periodo === '24h' && !aplicado.gravidade && !aplicado.origem && !aplicado.associacaoId && !aplicado.busca) aoContar(d.erros); })
      .catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, [aplicado, aoContar]);
  useEffect(carregar, [carregar]);

  const aplicar = () => setAplicado({ periodo, gravidade, origem, associacaoId, busca });
  const limpar = () => {
    setPeriodo('24h'); setGravidade(''); setOrigem(''); setAssociacaoId(''); setBusca('');
    setAplicado({ periodo: '24h', gravidade: '', origem: '', associacaoId: '', busca: '' });
  };

  return (
    <section aria-label="Erros do sistema">
      <form style={filtros} onSubmit={e => { e.preventDefault(); aplicar(); }}>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="e-per">Período</label>
          <select id="e-per" className={base.select} value={periodo} onChange={e => setPeriodo(e.target.value)}>{PERIODOS.map(p => <option key={p.valor} value={p.valor}>{p.rotulo}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="e-grav">Gravidade</label>
          <select id="e-grav" className={base.select} value={gravidade} onChange={e => setGravidade(e.target.value)}><option value="">Todas</option><option value="Erro">Erro</option><option value="Aviso">Aviso</option></select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="e-orig">Origem</label>
          <select id="e-orig" className={base.select} value={origem} onChange={e => setOrigem(e.target.value)}><option value="">Todas</option>{(dados?.origens ?? []).map(o => <option key={o}>{o}</option>)}</select></div>
        {(ehAdmin || associacoes.length > 1) && (
          <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="e-assoc">Associação</label>
            <select id="e-assoc" className={base.select} value={associacaoId} onChange={e => setAssociacaoId(e.target.value)}><option value="">Todas</option>{associacoes.map(a => <option key={a.id} value={a.id}>{a.nome}</option>)}</select></div>
        )}
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="e-busca">Buscar no texto</label>
          <input id="e-busca" className={base.input} value={busca} onChange={e => setBusca(e.target.value)} placeholder="ex.: 401, Rede" /></div>
        <button type="submit" className={base.btnPrimary}>Filtrar</button>
        <button type="button" className={base.btnSecondary} onClick={limpar}>Limpar</button>
      </form>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      {!dados && !erro && <p className={base.info}>Carregando...</p>}
      {dados && (dados.grupos.length === 0 ? <div className={base.vazio} data-testid="sem-erros">Nenhum erro no período.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13, minWidth: 820 }} data-testid="tabela-erros">
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
              <th style={{ padding: '6px 10px' }}>Última vez</th><th>Gravidade</th><th>Origem</th><th>Associação</th><th>Resumo</th><th style={{ textAlign: 'right' }}>Vezes</th>
            </tr></thead>
            <tbody>
              {dados.grupos.map(g => (
                <tr key={g.id} style={{ cursor: 'pointer' }} onClick={() => setAberto(g)} tabIndex={0} onKeyDown={e => { if (e.key === 'Enter') setAberto(g); }} data-testid="linha-erro">
                  <td style={cel}>{quando(g.ultima)}</td>
                  <td style={cel}><span className={base.status} style={g.gravidade === 'Erro' ? { background: '#fee2e2', color: '#b91c1c' } : { background: '#fef3c7', color: '#b45309' }}>{g.gravidade}</span></td>
                  <td style={cel}>{g.origem}</td>
                  <td style={cel}>{g.associacao ?? '—'}</td>
                  <td style={cel}>{g.mensagem}</td>
                  <td style={{ ...cel, textAlign: 'right' }}>{g.vezes > 1 ? `× ${g.vezes}` : '1'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ))}
      {dados && (
        <p className={base.info} style={{ marginTop: 10 }}>
          {dados.totalDeGrupos} tipo(s) de ocorrência, {dados.totalDeOcorrencias} no total
          {dados.totalDeGrupos > dados.grupos.length ? ` (mostrando as ${dados.grupos.length} mais recentes)` : ''}. Ocorrências iguais são agrupadas em uma linha.
          Guardadas por {dados.retencao} dias e depois apagadas sozinhas. Clique numa linha para ver os detalhes.
        </p>
      )}

      {aberto && (
        <div className={base.overlay} onClick={e => { if (e.target === e.currentTarget) setAberto(null); }} role="dialog" aria-modal="true" aria-label="Detalhe do erro">
          <div className={base.modal} style={{ maxWidth: 640 }}>
            <div className={base.modalTitulo}>{aberto.mensagem}</div>
            <div className={base.chips}>
              <span className={base.chip}><b>{aberto.gravidade}</b></span>
              <span className={base.chip}>{aberto.origem}</span>
              {aberto.associacao && <span className={base.chip}>{aberto.associacao}</span>}
            </div>
            <p className={base.modalTexto}>
              Última vez: <b>{quandoComAno(aberto.ultima)}</b> · {aberto.vezes} ocorrência{aberto.vezes > 1 ? 's' : ''}
              {aberto.vezes > 1 ? ` desde ${quandoComAno(aberto.primeira)}` : ''}
            </p>
            {aberto.detalhe && (<>
              <b style={{ fontSize: 13 }}>Detalhe técnico</b>
              <pre style={{ background: '#0b1220', color: '#e2e8f0', borderRadius: 8, padding: '10px 12px', fontSize: 12, whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>{aberto.detalhe}</pre>
            </>)}
            {aberto.orientacao && <div className={base.banner} style={{ margin: '10px 0' }}><b>O que fazer:</b> {aberto.orientacao}</div>}
            <div className={base.modalFooter}><button className={base.btnSecondary} onClick={() => setAberto(null)}>Fechar</button></div>
          </div>
        </div>
      )}
    </section>
  );
}

// ---------------------------------------------------------------- auditoria

function Auditoria() {
  const [periodo, setPeriodo] = useState('30d');
  const [usuarioId, setUsuarioId] = useState('');
  const [acao, setAcao] = useState('');
  const [entidade, setEntidade] = useState('');
  const [busca, setBusca] = useState('');
  const [aplicado, setAplicado] = useState({ periodo: '30d', usuarioId: '', acao: '', entidade: '', busca: '' });
  const [pagina, setPagina] = useState(1);
  const [dados, setDados] = useState<ListaDeAuditoria | null>(null);
  const [erro, setErro] = useState('');
  const [usuarios, setUsuarios] = useState<UsuarioResumo[]>([]);
  const [aberto, setAberto] = useState<RegistroDeAuditoria | null>(null);

  useEffect(() => { listarUsuarios().then(setUsuarios).catch(() => setUsuarios([])); }, []);
  const nomes = useMemo(() => new Map(usuarios.map(u => [u.id, u.nome])), [usuarios]);
  const quem = (id: string | null) => (id ? nomes.get(id) ?? 'Usuário removido' : 'Sistema (automático)');

  useEffect(() => {
    const horas = PERIODOS.find(p => p.valor === aplicado.periodo)?.horas ?? 24 * 30;
    setErro('');
    listarAuditoria({ de: desde(horas), usuarioId: aplicado.usuarioId, acao: aplicado.acao, entidade: aplicado.entidade, busca: aplicado.busca, pagina })
      .then(setDados).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, [aplicado, pagina]);

  const aplicar = () => { setPagina(1); setAplicado({ periodo, usuarioId, acao, entidade, busca }); };
  const limpar = () => {
    setPeriodo('30d'); setUsuarioId(''); setAcao(''); setEntidade(''); setBusca(''); setPagina(1);
    setAplicado({ periodo: '30d', usuarioId: '', acao: '', entidade: '', busca: '' });
  };
  const paginas = dados ? Math.max(1, Math.ceil(dados.total / dados.tamanhoDaPagina)) : 1;

  return (
    <section aria-label="Auditoria">
      <form style={filtros} onSubmit={e => { e.preventDefault(); aplicar(); }}>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="a-per">Período</label>
          <select id="a-per" className={base.select} value={periodo} onChange={e => setPeriodo(e.target.value)}>{PERIODOS.map(p => <option key={p.valor} value={p.valor}>{p.rotulo}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="a-quem">Quem fez</label>
          <select id="a-quem" className={base.select} value={usuarioId} onChange={e => setUsuarioId(e.target.value)}><option value="">Todos</option>{usuarios.map(u => <option key={u.id} value={u.id}>{u.nome}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="a-acao">Ação</label>
          <select id="a-acao" className={base.select} value={acao} onChange={e => setAcao(e.target.value)}><option value="">Todas</option>{(dados?.acoes ?? []).map(a => <option key={a} value={a}>{rotuloDaAcao(a)}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="a-ent">Sobre</label>
          <select id="a-ent" className={base.select} value={entidade} onChange={e => setEntidade(e.target.value)}><option value="">Tudo</option>{(dados?.entidades ?? []).map(a => <option key={a}>{a}</option>)}</select></div>
        <div className={base.field} style={{ marginBottom: 0 }}><label htmlFor="a-busca">Buscar no detalhe</label>
          <input id="a-busca" className={base.input} value={busca} onChange={e => setBusca(e.target.value)} placeholder="ex.: nome da pessoa" /></div>
        <button type="submit" className={base.btnPrimary}>Filtrar</button>
        <button type="button" className={base.btnSecondary} onClick={limpar}>Limpar</button>
      </form>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      {!dados && !erro && <p className={base.info}>Carregando...</p>}
      {dados && (dados.itens.length === 0 ? <div className={base.vazio}>Nenhum registro com esses filtros.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13, minWidth: 820 }} data-testid="tabela-auditoria">
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Quando</th><th>Quem fez</th><th>Ação</th><th>Sobre</th><th>Detalhe</th></tr></thead>
            <tbody>
              {dados.itens.map(r => (
                <tr key={r.id} style={{ cursor: 'pointer' }} onClick={() => setAberto(r)} tabIndex={0} onKeyDown={e => { if (e.key === 'Enter') setAberto(r); }} data-testid="linha-auditoria">
                  <td style={cel}>{quando(r.em)}</td><td style={cel}>{quem(r.usuarioId)}</td>
                  <td style={cel}><span className={base.chip}>{rotuloDaAcao(r.acao)}</span></td><td style={cel}>{r.entidade}</td><td style={cel}>{r.detalhe}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ))}
      {dados && (
        <div style={{ display: 'flex', gap: 10, alignItems: 'center', marginTop: 10, flexWrap: 'wrap' }}>
          <span className={base.info}>{dados.total} registro(s) · página {dados.pagina} de {paginas}. A auditoria é guardada sem prazo: só se acrescenta, nunca se altera nem se apaga.</span>
          <button className={`${base.btnSecondary} ${base.btnSm}`} disabled={pagina <= 1} onClick={() => setPagina(p => p - 1)}>Anterior</button>
          <button className={`${base.btnSecondary} ${base.btnSm}`} disabled={pagina >= paginas} onClick={() => setPagina(p => p + 1)}>Próxima</button>
        </div>
      )}

      {aberto && (
        <div className={base.overlay} onClick={e => { if (e.target === e.currentTarget) setAberto(null); }} role="dialog" aria-modal="true" aria-label="Detalhe do registro">
          <div className={base.modal}>
            <div className={base.modalTitulo}>{rotuloDaAcao(aberto.acao)}</div>
            <p className={base.modalTexto}>{quandoComAno(aberto.em)} · {quem(aberto.usuarioId)} · {aberto.entidade}</p>
            <p style={{ margin: '0 0 1rem' }}>{aberto.detalhe}</p>
            <p className={base.modalTexto}>Registro imutável.</p>
            <div className={base.modalFooter}><button className={base.btnSecondary} onClick={() => setAberto(null)}>Fechar</button></div>
          </div>
        </div>
      )}
    </section>
  );
}
