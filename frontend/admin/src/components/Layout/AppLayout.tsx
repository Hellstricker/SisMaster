import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { type ContadoresDaGestao, obterContadores } from '../../api/contadores';
import { useAuth } from '../../auth/AuthContext';
import { type Perfil, ROTULO_PERFIL } from '../../auth/sessao';
import { useThemeContext } from '../../contexts/ThemeContext';
import { AREA_ARBITROS } from '../../utils/area';
import acesso from '../../pages/Acesso/Acesso.module.css';
import styles from './AppLayout.module.css';

const iniciais = (nome: string) => nome.split(/\s+/).filter(Boolean).map(p => p[0]).slice(0, 2).join('').toUpperCase();

/** Título padrão da aba por trecho do endereço; as telas com nome próprio (campeonato, temporada...) refinam com useTitulo. */
const TITULOS: [RegExp, string][] = [
  [/\/inscricoes$/, 'Inscrições'], [/\/financeiro$/, 'Financeiro'], [/\/equipes-inscritas$/, 'Equipes inscritas'], [/\/equipes$/, 'Equipes'],
  [/\/fases$/, 'Fases'], [/\/classificacao$/, 'Classificação'], [/\/jogos$/, 'Jogos'], [/\/sumula/, 'Súmula'], [/^\/jogos\//, 'Jogo'],
  [/\/categorias$/, 'Categorias'], [/\/locais$/, 'Locais'], [/\/pagina-publica$/, 'Página pública'], [/\/noticias/, 'Notícias'], [/\/mailing$/, 'Mailing'],
  [/\/textos-legais$/, 'Textos legais'], [/\/pagamento$/, 'Pagamento'], [/\/periodos$/, 'Períodos'], [/\/pedidos-de-correcao$/, 'Pedidos de correção'],
  [/\/associados$/, 'Associados do período'], [/\/diretoria$/, 'Diretoria'], [/\/balanco$/, 'Balanço do período'],
  [/^\/temporadas\//, 'Temporada'], [/^\/campeonatos\//, 'Campeonato'], [/^\/associacoes\//, 'Associação'],
  [/^\/usuarios\/contas-do-site/, 'Contas do site'], [/^\/usuarios/, 'Usuários e perfis'], [/^\/cobranca-sistema/, 'Cobrança do sistema'], [/^\/logs/, 'Logs'], [/^\/acessos-ao-site/, 'Acessos ao site'],
  [/^\/minha-conta/, 'Minha conta'], [/^\/(associacoes)?$/, 'Associações'],
];

export default function AppLayout() {
  const { pathname } = useLocation();
  const itensDoMenu = useRef<HTMLDivElement>(null);
  const { theme, toggle } = useThemeContext();
  const { usuario, sair, trocarPerfil } = useAuth();
  const navigate = useNavigate();
  const [aberto, setAberto] = useState(false);
  const caixa = useRef<HTMLDivElement>(null);
  const [versao, setVersao] = useState<string | null>(null);
  const [menuLateral, setMenuLateral] = useState(false);
  const [contadores, setContadores] = useState<ContadoresDaGestao | null>(null);
  const ultimaBusca = useRef(0);

  // Versão do sistema no ar (para dizer ao suporte exatamente o que está rodando).
  useEffect(() => {
    fetch(`${import.meta.env.VITE_API_URL ?? ''}/api/versao`)
      .then(r => (r.ok ? r.json() : null))
      .then(v => { if (v?.versao) setVersao(`v${v.versao} (${v.commit})`); })
      .catch(() => {});
  }, []);

  // Contadores do menu lateral: ao abrir, ao trocar de tela (no máximo a cada 30 s) e a cada 5 minutos.
  useEffect(() => {
    if (AREA_ARBITROS || !usuario) return;
    const agora = Date.now();
    if (agora - ultimaBusca.current < 30_000) return;
    ultimaBusca.current = agora;
    void obterContadores().then(c => { if (c) setContadores(c); });
  }, [pathname, usuario]);
  useEffect(() => {
    if (AREA_ARBITROS || !usuario) return;
    const id = window.setInterval(() => { ultimaBusca.current = Date.now(); void obterContadores().then(c => { if (c) setContadores(c); }); }, 300_000);
    return () => window.clearInterval(id);
  }, [usuario]);
  useEffect(() => { setMenuLateral(false); }, [pathname]);

  useEffect(() => {
    if (!aberto) return;
    const fora = (e: MouseEvent) => { if (!caixa.current?.contains(e.target as Node)) setAberto(false); };
    document.addEventListener('mousedown', fora);
    return () => document.removeEventListener('mousedown', fora);
  }, [aberto]);

  // Título da aba pela rota. É efeito de layout para rodar antes dos efeitos das telas, que refinam o título com o nome do campeonato etc.
  useLayoutEffect(() => {
    const achado = TITULOS.find(([re]) => re.test(pathname));
    document.title = `${achado ? achado[1] + ' · ' : ''}SisMaster`;
  }, [pathname]);

  // Menu do usuário: Esc fecha (devolvendo o foco ao botão); setas percorrem os itens.
  useEffect(() => {
    if (!aberto) return;
    const lista = () => [...(itensDoMenu.current?.querySelectorAll<HTMLElement>('[role=menuitem]') ?? [])];
    lista()[0]?.focus();
    const tecla = (e: KeyboardEvent) => {
      if (e.key === 'Escape') { setAberto(false); caixa.current?.querySelector<HTMLElement>('button')?.focus(); return; }
      if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
      const itens = lista(); if (!itens.length) return;
      e.preventDefault();
      const i = itens.indexOf(document.activeElement as HTMLElement);
      itens[(i + (e.key === 'ArrowDown' ? 1 : -1) + itens.length) % itens.length].focus();
    };
    document.addEventListener('keydown', tecla);
    return () => document.removeEventListener('keydown', tecla);
  }, [aberto]);

  /** Os outros perfis que a conta pode usar nesta área (só aparece com mais de um). */
  const outrosPerfis = (usuario?.perfisDaArea ?? []).filter(p => p !== usuario?.perfil);

  async function mudarPerfil(perfil: Perfil) {
    try {
      await trocarPerfil(perfil);
      // Recarrega a área: telas e menus dependem do perfil e não devem guardar nada do perfil anterior.
      window.location.assign(AREA_ARBITROS ? '/arbitros/' : '/admin/');
    } catch (e) {
      window.alert(e instanceof Error ? e.message : 'Não foi possível trocar de perfil.');
    }
  }

  function deslogar() {
    sair();
    navigate('/entrar', { replace: true });
  }

  return (
    <div className={styles.shell}>
      <a className={styles.pular} href="#conteudo" onClick={e => { e.preventDefault(); const m = document.getElementById('conteudo'); m?.focus(); m?.scrollIntoView(); }}>Pular para o conteúdo</a>
      <header className={styles.header}>
        <div style={{ display: 'flex', alignItems: 'center' }}>
        {!AREA_ARBITROS && usuario && (
          <button className={styles.hamburguer} aria-label="Abrir o menu" aria-expanded={menuLateral} onClick={() => setMenuLateral(v => !v)}>☰ Menu</button>
        )}
        <Link className={styles.logo} to="/" aria-label="Ir para o início">{AREA_ARBITROS ? 'SisMaster · Árbitros' : 'SisMaster'}</Link>
        </div>
        <div className={acesso.direita}>
          <button
            className={styles.themeBtn}
            onClick={toggle}
            aria-label={theme === 'dark' ? 'Mudar para tema claro' : 'Mudar para tema escuro'}
          >
            {theme === 'dark' ? (
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <circle cx="12" cy="12" r="5"/><line x1="12" y1="1" x2="12" y2="3"/><line x1="12" y1="21" x2="12" y2="23"/>
                <line x1="4.22" y1="4.22" x2="5.64" y2="5.64"/><line x1="18.36" y1="18.36" x2="19.78" y2="19.78"/>
                <line x1="1" y1="12" x2="3" y2="12"/><line x1="21" y1="12" x2="23" y2="12"/>
                <line x1="4.22" y1="19.78" x2="5.64" y2="18.36"/><line x1="18.36" y1="5.64" x2="19.78" y2="4.22"/>
              </svg>
            ) : (
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/>
              </svg>
            )}
            {theme === 'dark' ? 'Claro' : 'Escuro'}
          </button>

          {usuario && (
            <div className={acesso.usuario} ref={caixa}>
              <button className={acesso.usuarioBtn} onClick={() => setAberto(a => !a)} aria-label="Menu do usuário" aria-haspopup="menu" aria-expanded={aberto}>
                <span className={acesso.avatar}>{iniciais(usuario.nome)}</span>
                <span>{usuario.nome}</span> ▾
              </button>
              {aberto && (
                <div className={acesso.menu} role="menu" ref={itensDoMenu}>
                  <div className={acesso.menuQuem}>{usuario.nome}<span>{ROTULO_PERFIL[usuario.perfil]}</span></div>
                  {AREA_ARBITROS && <Link className={acesso.menuItem} role="menuitem" to="/" onClick={() => setAberto(false)}>Jogos do dia</Link>}
                  {outrosPerfis.length > 0 && (
                    <>
                      <div className={acesso.menuSecao}>Trocar perfil</div>
                      {outrosPerfis.map(p => (
                        <button key={p} className={acesso.menuItem} role="menuitem" onClick={() => void mudarPerfil(p)}>{ROTULO_PERFIL[p]}</button>
                      ))}
                    </>
                  )}
                  <Link className={acesso.menuItem} role="menuitem" to="/minha-conta" onClick={() => setAberto(false)}>Minha conta e senha</Link>
                  <button className={acesso.menuItem} role="menuitem" onClick={deslogar}>Sair</button>
                  {versao && <div className={styles.versao} data-testid="versao">SisMaster {versao}</div>}
                </div>
              )}
            </div>
          )}
        </div>
      </header>
      <div className={styles.corpo}>
        {!AREA_ARBITROS && usuario && (
          <nav className={`${styles.lateral} ${menuLateral ? styles.lateralAberta : ''}`} aria-label="Menu principal">
            <NavLink to="/" end className={({ isActive }) => `${styles.item} ${isActive ? styles.itemOn : ''}`}>
              <span>Início</span>
              {(contadores?.inicio ?? 0) > 0 && <span className={styles.contador} title="Pedidos de inscrição esperando análise" aria-label={`${contadores!.inicio} pedidos esperando análise`}>{contadores!.inicio}</span>}
            </NavLink>
            <div className={styles.grupo}>Administração</div>
            <NavLink to="/usuarios" className={({ isActive }) => `${styles.item} ${isActive ? styles.itemOn : ''}`}><span>Usuários e perfis</span></NavLink>
            {usuario.perfil === 'Administrador' && (
              <NavLink to="/acessos-ao-site" className={({ isActive }) => `${styles.item} ${isActive ? styles.itemOn : ''}`}><span>Acessos ao site</span></NavLink>
            )}
            <NavLink to="/logs" className={({ isActive }) => `${styles.item} ${isActive ? styles.itemOn : ''}`}>
              <span>Logs</span>
              {(contadores?.logs ?? 0) > 0 && <span className={`${styles.contador} ${(contadores!.logs ?? 0) >= 10 ? '' : styles.contadorLeve}`} title="Erros nas últimas 24 horas" aria-label={`${contadores!.logs} erros nas últimas 24 horas`}>{contadores!.logs}</span>}
            </NavLink>
            {usuario.perfil === 'Administrador' && (
              <NavLink to="/cobranca-sistema" className={({ isActive }) => `${styles.item} ${isActive ? styles.itemOn : ''}`}><span>Cobrança do sistema</span></NavLink>
            )}
          </nav>
        )}
        {menuLateral && <div className={styles.cortina} onClick={() => setMenuLateral(false)} aria-hidden="true" />}
        <main className={styles.main} id="conteudo" tabIndex={-1}>
          <Outlet />
        </main>
      </div>
    </div>
  );
}
