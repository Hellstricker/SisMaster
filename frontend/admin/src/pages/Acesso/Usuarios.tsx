import { useEffect, useMemo, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import { type Perfil, ROTULO_PERFIL } from '../../auth/sessao';
import { type Associacao, listarAssociacoes } from '../../api/associacoes';
import {
  type AcaoUsuario, type UsuarioResumo,
  acaoNoUsuario, criarUsuario, editarUsuario, listarUsuarios,
} from '../../api/usuarios';
import AbasDeUsuarios from '../../components/AbasDeUsuarios';
import { formatarDataHora } from '../../utils/formatacao';
import styles from '../Associacoes/ListaAssociacoes.module.css';
import local from './Usuarios.module.css';

const PERFIS: Perfil[] = ['Administrador', 'AdministradorDeAssociacao', 'Arbitro', 'Transmissao'];

interface Form {
  id?: string;
  nome: string;
  email: string;
  perfis: Perfil[];
  associacoes: string[];
}

/** Só quem é apenas Administrador (global) não precisa de associação marcada. */
const precisaDeAssociacao = (perfis: Perfil[]) => perfis.some(p => p !== 'Administrador');

const DESCRICAO_PERFIL: Record<Perfil, string> = {
  Administrador: 'Global: todas as associações e configurações. Só outro Administrador concede.',
  AdministradorDeAssociacao: 'Gestão das associações marcadas.',
  Arbitro: 'Súmula e mesa das associações marcadas.',
  Transmissao: 'Só jogos do dia e faixa do placar.',
};

const TEXTO_CONFIRMA: Record<AcaoUsuario, (u: UsuarioResumo) => string> = {
  desativar: u => `Desativar ${u.nome}? A pessoa deixa de conseguir entrar; nada é apagado e dá para reativar depois.`,
  reativar: u => `Reativar ${u.nome}? A pessoa volta a poder entrar com a senha dela.`,
  desbloquear: u => `Liberar o acesso de ${u.nome}, bloqueado por tentativas de senha erradas?`,
  'redefinir-senha': u => `Anular a senha atual de ${u.nome} e enviar para ${u.email} um link para definir uma nova? A senha atual deixa de valer agora.`,
};

export default function Usuarios() {
  const { usuario: eu } = useAuth();
  const global = eu?.perfil === 'Administrador';
  const perfisPermitidos = global ? PERFIS : (['Arbitro'] as Perfil[]);

  const [usuarios, setUsuarios] = useState<UsuarioResumo[]>([]);
  const [associacoes, setAssociacoes] = useState<Associacao[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [filtroPerfil, setFiltroPerfil] = useState('');
  const [filtroSituacao, setFiltroSituacao] = useState('');
  const [busca, setBusca] = useState('');
  const [ordem, setOrdem] = useState<{ col: 'nome' | 'situacao' | 'acesso'; asc: boolean }>({ col: 'nome', asc: true });
  const [menuAberto, setMenuAberto] = useState<string | null>(null);

  const [form, setForm] = useState<Form | null>(null);
  const [erroForm, setErroForm] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [confirma, setConfirma] = useState<{ usuario: UsuarioResumo; acao: AcaoUsuario } | null>(null);
  /** O e-mail digitado já é de uma conta: pergunta se os perfis devem ser somados a ela. */
  const [contaExistente, setContaExistente] = useState<{ jogador: boolean } | null>(null);

  async function carregar() {
    try {
      setErro('');
      const [u, a] = await Promise.all([listarUsuarios(), listarAssociacoes()]);
      setUsuarios(u);
      setAssociacoes(a);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os usuários.');
    } finally {
      setCarregando(false);
    }
  }
  useEffect(() => { void carregar(); }, []);
  useEffect(() => {
    if (!menuAberto) return;
    const fechar = () => setMenuAberto(null);
    document.addEventListener('click', fechar);
    return () => document.removeEventListener('click', fechar);
  }, [menuAberto]);

  const nomeDaAssociacao = useMemo(() => new Map(associacoes.map(a => [a.id, a.sigla || a.nome])), [associacoes]);

  const visiveis = usuarios.filter(u => {
    const q = busca.trim().toLowerCase();
    return (!q || u.nome.toLowerCase().includes(q) || u.email.toLowerCase().includes(q))
      && (!filtroPerfil || u.perfis.includes(filtroPerfil as Perfil))
      && (!filtroSituacao || u.situacao === filtroSituacao);
  });

  const ordenadas = [...visiveis].sort((a, b) => {
    const d = ordem.col === 'nome' ? a.nome.localeCompare(b.nome, 'pt-BR')
      : ordem.col === 'situacao' ? a.situacao.localeCompare(b.situacao, 'pt-BR')
        : (a.ultimoAcesso ?? '').localeCompare(b.ultimoAcesso ?? '');
    return ordem.asc ? d : -d;
  });
  const ordenarPor = (col: 'nome' | 'situacao' | 'acesso') => setOrdem(o => ({ col, asc: o.col === col ? !o.asc : true }));
  const seta = (col: string) => (ordem.col === col ? (ordem.asc ? ' ▲' : ' ▼') : '');

  const novo = () => {
    setErroForm('');
    setForm({
      nome: '', email: '', perfis: [perfisPermitidos[perfisPermitidos.length - 1]],
      associacoes: !global && eu?.associacoes.length === 1 ? [...eu.associacoes] : [],
    });
  };
  const editar = (u: UsuarioResumo) => {
    setErroForm('');
    setForm({ id: u.id, nome: u.nome, email: u.email, perfis: u.perfis.length ? [...u.perfis] : ['Arbitro'], associacoes: [...u.associacoes] });
  };

  const alternarPerfil = (p: Perfil) =>
    setForm(f => f && ({ ...f, perfis: f.perfis.includes(p) ? f.perfis.filter(x => x !== p) : PERFIS.filter(x => x === p || f.perfis.includes(x)) }));

  const alternarAssociacao = (id: string) =>
    setForm(f => f && ({ ...f, associacoes: f.associacoes.includes(id) ? f.associacoes.filter(x => x !== id) : [...f.associacoes, id] }));

  async function salvar(somarAContaExistente = false) {
    if (!form) return;
    if (form.nome.trim().length < 3) return setErroForm('Informe o nome (mínimo 3 letras).');
    if (!form.id && !/^\S+@\S+\.\S+$/.test(form.email.trim())) return setErroForm('Informe um e-mail válido.');
    if (form.perfis.length === 0) return setErroForm('Marque ao menos um perfil.');
    if (precisaDeAssociacao(form.perfis) && form.associacoes.length === 0) return setErroForm('Marque ao menos uma associação.');
    setSalvando(true);
    setErroForm('');
    try {
      const dados = { nome: form.nome.trim(), perfis: form.perfis, associacoes: precisaDeAssociacao(form.perfis) ? form.associacoes : [] };
      if (form.id) {
        await editarUsuario(form.id, dados);
        setAviso('Alterações salvas.');
      } else {
        const r = await criarUsuario({ ...dados, email: form.email.trim(), somarAContaExistente });
        if ('contaExistente' in r) {
          setContaExistente({ jogador: r.jogador });
          return;
        }
        setContaExistente(null);
        setAviso(somarAContaExistente
          ? `Perfis somados à conta ${form.email.trim()}. Avisamos a pessoa por e-mail; ela entra com a senha que já tem.`
          : `Usuário criado. Enviamos para ${form.email.trim()} um link (vale 3 dias) para a pessoa definir a própria senha.`);
      }
      setForm(null);
      await carregar();
    } catch (e) {
      setContaExistente(null);
      setErroForm(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  async function confirmar() {
    if (!confirma) return;
    const { usuario, acao } = confirma;
    setSalvando(true);
    try {
      await acaoNoUsuario(usuario.id, acao);
      setAviso(acao === 'redefinir-senha' ? `Link para definir uma nova senha enviado para ${usuario.email}.` : 'Feito.');
      setConfirma(null);
      await carregar();
    } catch (e) {
      setConfirma(null);
      setErro(e instanceof Error ? e.message : 'Não foi possível concluir a ação.');
    } finally {
      setSalvando(false);
    }
  }

  const vinculos = (u: UsuarioResumo) =>
    u.perfis.length === 1 && u.perfis[0] === 'Administrador' ? 'Todas' : u.associacoes.map(a => nomeDaAssociacao.get(a) ?? '—').join(', ') || '—';

  return (
    <div className={`${styles.page} ${local.larga}`}>
      <div className={styles.topbar}>
        <div className={styles.titulo}>
          Usuários e perfis
          <span className={styles.badge}>{usuarios.length}</span>
        </div>
        <button className={styles.btnPrimary} onClick={novo}>+ Novo usuário</button>
      </div>

      {global && <AbasDeUsuarios ativa="equipe" />}
      <div className={styles.searchRow}>
        <input className={styles.input} placeholder="Buscar por nome ou e-mail..." value={busca} onChange={e => setBusca(e.target.value)} />
        <select className={styles.select} value={filtroPerfil} onChange={e => setFiltroPerfil(e.target.value)} aria-label="Perfil">
          <option value="">Todos os perfis</option>
          {PERFIS.map(p => <option key={p} value={p}>{ROTULO_PERFIL[p]}</option>)}
        </select>
        <select className={styles.select} value={filtroSituacao} onChange={e => setFiltroSituacao(e.target.value)} aria-label="Situação">
          <option value="">Todas as situações</option>
          <option value="Ativo">Ativos</option>
          <option value="Desativado">Desativados</option>
          <option value="Bloqueado">Bloqueados</option>
        </select>
      </div>

      {aviso && <p className={styles.info} role="status">{aviso}</p>}
      {carregando && <p className={styles.info}>Carregando...</p>}
      {erro && <p className={styles.erroGlobal}>{erro}</p>}
      {!carregando && !erro && visiveis.length === 0 && <p className={styles.empty}>Nenhum usuário encontrado.</p>}

      {ordenadas.length > 0 && (
        <div className={local.tabelaWrap}>
          <table className={local.tabela}>
            <thead>
              <tr>
                <th aria-sort={ordem.col === 'nome' ? (ordem.asc ? 'ascending' : 'descending') : 'none'}><button className={local.thOrdem} onClick={() => ordenarPor('nome')}>Nome{seta('nome')}</button></th>
                <th>E-mail</th>
                <th>Perfis</th>
                <th>Associações</th>
                <th><button className={local.thOrdem} onClick={() => ordenarPor('acesso')}>Último acesso{seta('acesso')}</button></th>
                <th><button className={local.thOrdem} onClick={() => ordenarPor('situacao')}>Situação{seta('situacao')}</button></th>
                <th>Ação</th>
              </tr>
            </thead>
            <tbody>
              {ordenadas.map(u => {
                const souEu = u.id === eu?.id;
                return (
                  <tr key={u.id}>
                    <td data-rotulo="Nome"><b>{u.nome}</b>{souEu && <span className={local.voce}> (você)</span>}</td>
                    <td data-rotulo="E-mail" className={local.email}>{u.email}</td>
                    <td data-rotulo="Perfis">{u.perfis.length ? u.perfis.map(p => <span key={p} className={local.perfil}>{ROTULO_PERFIL[p]}</span>) : '—'}{u.jogador && <span className={local.perfil}>Jogador</span>}</td>
                    <td data-rotulo="Associações">{vinculos(u)}</td>
                    <td data-rotulo="Último acesso" className={local.mutado}>{u.ultimoAcesso ? formatarDataHora(u.ultimoAcesso) : 'nunca'}</td>
                    <td data-rotulo="Situação">
                      <span className={`${styles.pill} ${u.situacao === 'Ativo' ? styles.pillAtiva : styles.pillInativa}`}>{u.situacao}</span>
                      {u.senhaTemporaria && <span className={local.aguardando}>aguardando 1º acesso</span>}
                    </td>
                    <td data-rotulo="Ação" onClick={e => e.stopPropagation()}>
                      <div className={local.acoesLinha}>
                        {u.situacao === 'Desativado'
                          ? <button className={styles.btnToggle} onClick={() => setConfirma({ usuario: u, acao: 'reativar' })}>Reativar</button>
                          : <button className={styles.btnToggle} onClick={() => editar(u)}>Editar</button>}
                        <span className={local.menuWrap}>
                          <button className={styles.btnToggle} aria-haspopup="menu" aria-expanded={menuAberto === u.id} aria-label={`Mais ações de ${u.nome}`}
                            onClick={() => setMenuAberto(menuAberto === u.id ? null : u.id)}>⋯</button>
                          {menuAberto === u.id && (
                            <div className={local.menu} role="menu">
                              {u.situacao === 'Desativado' && <button role="menuitem" onClick={() => { setMenuAberto(null); editar(u); }}>Editar</button>}
                              {u.situacao === 'Bloqueado' && <button role="menuitem" onClick={() => { setMenuAberto(null); setConfirma({ usuario: u, acao: 'desbloquear' }); }}>Desbloquear</button>}
                              <button role="menuitem" onClick={() => { setMenuAberto(null); setConfirma({ usuario: u, acao: 'redefinir-senha' }); }}>Redefinir senha</button>
                              {u.situacao !== 'Desativado' && !souEu && <button role="menuitem" onClick={() => { setMenuAberto(null); setConfirma({ usuario: u, acao: 'desativar' }); }}>Desativar</button>}
                            </div>
                          )}
                        </span>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {form && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget && !salvando) setForm(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>{form.id ? 'Editar usuário' : 'Novo usuário'}</h2>

            <div className={styles.field}>
              <label htmlFor="u-nome">Nome</label>
              <input id="u-nome" className={styles.input} value={form.nome} onChange={e => setForm({ ...form, nome: e.target.value })} />
            </div>
            <div className={styles.field}>
              <label htmlFor="u-email">E-mail (é o login)</label>
              <input id="u-email" className={styles.input} type="email" value={form.email} readOnly={!!form.id}
                onChange={e => setForm({ ...form, email: e.target.value })} />
            </div>
            <div className={styles.field}>
              <label>Perfis (a pessoa escolhe com qual entrar quando tiver mais de um na mesma área)</label>
              {perfisPermitidos.map(p => (
                <label key={p} style={{ display: 'flex', gap: 8, alignItems: 'flex-start', fontWeight: 400 }}>
                  <input type="checkbox" style={{ width: 'auto', height: 'auto', flex: 'none', marginTop: 3 }}
                    checked={form.perfis.includes(p)} disabled={form.id === eu?.id || perfisPermitidos.length === 1}
                    onChange={() => alternarPerfil(p)} />
                  <span><b>{ROTULO_PERFIL[p]}</b><br /><small>{DESCRICAO_PERFIL[p]}</small></span>
                </label>
              ))}
              <small>O perfil de Jogador não se marca aqui: a própria pessoa o soma no site ("Ativar minha conta de jogador").</small>
            </div>
            {precisaDeAssociacao(form.perfis) && (
              <div className={styles.field}>
                <label>Associações que pode acessar</label>
                {associacoes.filter(a => global || eu?.associacoes.includes(a.id)).map(a => (
                  <label key={a.id} style={{ display: 'flex', gap: 8, alignItems: 'center', fontWeight: 400 }}>
                    <input type="checkbox" style={{ width: 'auto', height: 'auto', flex: 'none' }}
                      checked={form.associacoes.includes(a.id)} onChange={() => alternarAssociacao(a.id)} />
                    {a.nome} ({a.sigla})
                  </label>
                ))}
              </div>
            )}
            {!form.id && (
              <p className={styles.info}>Ao salvar, o sistema envia por e-mail um link para a pessoa definir a própria senha (vale 3 dias). Ninguém, nem você, vê a senha.</p>
            )}
            {erroForm && <span className={styles.fieldErro}>{erroForm}</span>}

            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setForm(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={() => salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}

      {form && contaExistente && (
        <div className={styles.overlay}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Já existe uma conta com este e-mail</h2>
            <p>
              A conta <b>{form.email.trim()}</b> {contaExistente.jogador ? 'é do site público (perfil Jogador)' : 'já existe'}.
              Somar a ela: <b>{form.perfis.map(p => ROTULO_PERFIL[p]).join(' e ')}</b>.
            </p>
            <p className={styles.info}>
              A pessoa continua com a mesma senha: não enviamos link de senha. Ela recebe um aviso por e-mail e, ao entrar pela Gestão
              ou pela área de árbitros, escolhe com qual perfil entrar.
            </p>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setContaExistente(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={() => salvar(true)} disabled={salvando}>{salvando ? 'Aguarde...' : 'Somar perfis a esta conta'}</button>
            </div>
          </div>
        </div>
      )}

      {confirma && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget && !salvando) setConfirma(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Confirmar</h2>
            <p>{TEXTO_CONFIRMA[confirma.acao](confirma.usuario)}</p>
            <div className={styles.modalFooter}>
              <button className={styles.btnSecondary} onClick={() => setConfirma(null)} disabled={salvando}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={confirmar} disabled={salvando}>{salvando ? 'Aguarde...' : 'Confirmar'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
