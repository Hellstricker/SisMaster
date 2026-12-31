'use client';

import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import { useEffect, useRef, useState } from 'react';
import { aoMudarSessao, chamarApi, lerSessao, sair, type SessaoDoSite } from '@/lib/sessao';

const LINKS_DO_SITE: [string, string][] = [
  ['/', 'Início'],
  ['/campeonatos', 'Campeonatos'],
  ['/noticias', 'Notícias'],
  ['/a-associacao', 'A associação'],
  ['/contato', 'Contato'],
];

/** Páginas que só fazem sentido com a pessoa conectada: ao sair da conta (aqui ou em outra aba), voltam para o início. */
const PAGINAS_DA_CONTA = ['/minha-conta', '/minhas-inscricoes', '/associe-se', '/inscricao', '/convites'];
const ehDaConta = (caminho: string) => PAGINAS_DA_CONTA.some(p => caminho === p || caminho.startsWith(p + '/'));

/**
 * Item do menu da conta. Estando já na página de destino, o Next só troca o "#" sem avisar a página; então navega na mão
 * (history + "hashchange") e fecha o menu. Em qualquer outro caso é um link comum.
 */
function ItemDoMenu({ href, caminho, aoEscolher, children }: { href: string; caminho: string; aoEscolher: () => void; children: React.ReactNode }) {
  const destino = href.split('#')[0];
  function clicar(e: React.MouseEvent<HTMLAnchorElement>) {
    aoEscolher();
    if (destino === caminho && !e.metaKey && !e.ctrlKey && !e.shiftKey) {
      e.preventDefault();
      if (window.location.pathname + window.location.hash !== href) {
        window.history.pushState(null, '', href);
        window.dispatchEvent(new Event('hashchange'));
      }
    }
  }
  return <Link href={href} onClick={clicar}>{children}</Link>;
}

/** O cabeçalho do site: navegação do site, menu da pessoa ("Olá, Fulano") e, no celular, um botão "Menu" com tudo numa lista só. */
export default function Cabecalho({ sigla }: { sigla: string }) {
  const caminho = usePathname() ?? '/';
  const router = useRouter();
  const estavaConectada = useRef(false);
  const [sessao, setSessao] = useState<SessaoDoSite | null>(null);
  const [pronto, setPronto] = useState(false);
  const [pendencias, setPendencias] = useState(0);
  const [menuDaPessoa, setMenuDaPessoa] = useState(false);
  const [menuDoCelular, setMenuDoCelular] = useState(false);
  const refPessoa = useRef<HTMLDivElement>(null);
  const refCabecalho = useRef<HTMLElement>(null);

  useEffect(() => {
    const atualizar = () => setSessao(lerSessao());
    atualizar();
    setPronto(true);
    return aoMudarSessao(atualizar);
  }, []);

  // Saiu da conta numa página que depende dela: não deixa os dados dela na tela.
  useEffect(() => {
    if (!pronto) return;
    if (sessao) { estavaConectada.current = true; return; }
    if (estavaConectada.current && ehDaConta(caminho)) router.replace('/');
    estavaConectada.current = false;
  }, [sessao, pronto, caminho, router]);

  // Fecha os menus ao trocar de página.
  useEffect(() => { setMenuDaPessoa(false); setMenuDoCelular(false); }, [caminho]);

  // Inscrições aprovadas que aguardam o pagamento da taxa: o ponto de aviso do menu.
  useEffect(() => {
    if (!sessao) { setPendencias(0); return; }
    let vivo = true;
    void chamarApi<{ inscricoes: { situacao: string }[] }>('GET', '/api/participante/inscricoes').then(r => {
      if (vivo && r.ok) setPendencias(r.dados.inscricoes.filter(i => i.situacao === 'AguardandoPagamento').length);
    });
    return () => { vivo = false; };
  }, [sessao, caminho]);

  // Esc fecha os menus; clique fora fecha o menu da pessoa.
  useEffect(() => {
    const tecla = (e: KeyboardEvent) => { if (e.key === 'Escape') { setMenuDaPessoa(false); setMenuDoCelular(false); } };
    const fora = (e: MouseEvent) => { if (refPessoa.current && !refPessoa.current.contains(e.target as Node)) setMenuDaPessoa(false); };
    document.addEventListener('keydown', tecla);
    document.addEventListener('mousedown', fora);
    return () => { document.removeEventListener('keydown', tecla); document.removeEventListener('mousedown', fora); };
  }, []);

  const ativo = (href: string) => (href === '/' ? caminho === '/' : caminho === href || caminho.startsWith(href + '/'));
  const primeiroNome = sessao?.usuario.nome.split(' ')[0] ?? '';
  const aviso = pendencias > 0 ? <span className="ponto" role="img" aria-label={`${pendencias} ${pendencias === 1 ? 'pendência' : 'pendências'}`}>{pendencias}</span> : null;

  function irParaOConteudo(e: React.MouseEvent) {
    e.preventDefault();
    const main = document.querySelector('main') as HTMLElement | null;
    if (!main) return;
    main.tabIndex = -1;
    main.focus();
    main.scrollIntoView();
  }

  return (
    <>
      <a className="pular" href="#conteudo" onClick={irParaOConteudo}>Pular para o conteúdo</a>
      <header className="top" ref={refCabecalho}>
        <div className="wrap">
          <Link className="logo" href="/"><i />{sigla}</Link>
          <nav aria-label="Principal" className="nav-site">
            {LINKS_DO_SITE.map(([href, nome]) => (
              <Link key={href} href={href} aria-current={ativo(href) ? 'page' : undefined}>{nome}</Link>
            ))}
          </nav>

          <div className="conta-topo">
            {pronto && !sessao && <Link className="btn ghost" href="/entrar?aba=entrar">Entrar</Link>}
            {pronto && sessao && (
              <div className="usr-wrap" ref={refPessoa}>
                <button type="button" className="usr" aria-expanded={menuDaPessoa} aria-controls="menu-da-pessoa" onClick={() => setMenuDaPessoa(v => !v)}>
                  <span className="av" aria-hidden="true">{primeiroNome.charAt(0).toUpperCase()}{aviso}</span>
                  <span>Olá, {primeiroNome} <span aria-hidden="true">▾</span></span>
                </button>
                {menuDaPessoa && (
                  <div className="pop" id="menu-da-pessoa">
                    <div className="qm"><b>{sessao.usuario.nome}</b></div>
                    <ItemDoMenu href="/minhas-inscricoes" caminho={caminho} aoEscolher={() => setMenuDaPessoa(false)}>Minhas inscrições {aviso}</ItemDoMenu>
                    <ItemDoMenu href="/associe-se" caminho={caminho} aoEscolher={() => setMenuDaPessoa(false)}>Associe-se</ItemDoMenu>
                    <ItemDoMenu href="/minha-conta#parcelas" caminho={caminho} aoEscolher={() => setMenuDaPessoa(false)}>Parcelas e pagamentos</ItemDoMenu>
                    <ItemDoMenu href="/minha-conta" caminho={caminho} aoEscolher={() => setMenuDaPessoa(false)}>Minha conta</ItemDoMenu>
                    <hr />
                    <button type="button" className="sair" onClick={() => sair()}>Sair da conta</button>
                  </div>
                )}
              </div>
            )}
            <button type="button" className="btn-menu" aria-expanded={menuDoCelular} aria-controls="painel-menu" onClick={() => setMenuDoCelular(v => !v)}>
              <span aria-hidden="true">{menuDoCelular ? '✕' : '☰'}</span> {menuDoCelular ? 'Fechar' : 'Menu'}
              {!menuDoCelular && aviso}
            </button>
          </div>
        </div>

        {menuDoCelular && (
          <div className="painel-menu" id="painel-menu">
            {pronto && sessao && (
              <>
                <p className="grupo">Minha área</p>
                <ItemDoMenu href="/minhas-inscricoes" caminho={caminho} aoEscolher={() => setMenuDoCelular(false)}>Minhas inscrições {aviso}</ItemDoMenu>
                <ItemDoMenu href="/associe-se" caminho={caminho} aoEscolher={() => setMenuDoCelular(false)}>Associe-se</ItemDoMenu>
                <ItemDoMenu href="/minha-conta#parcelas" caminho={caminho} aoEscolher={() => setMenuDoCelular(false)}>Parcelas e pagamentos</ItemDoMenu>
                <ItemDoMenu href="/minha-conta" caminho={caminho} aoEscolher={() => setMenuDoCelular(false)}>Minha conta</ItemDoMenu>
              </>
            )}
            <p className="grupo">O site</p>
            {LINKS_DO_SITE.map(([href, nome]) => (
              <Link key={href} href={href} aria-current={ativo(href) ? 'page' : undefined}>{nome}</Link>
            ))}
            {pronto && !sessao && <Link href="/entrar?aba=entrar" className="destaque">Entrar ou criar conta</Link>}
            {pronto && sessao && <button type="button" className="sair" onClick={() => sair()}>Sair da conta</button>}
          </div>
        )}
      </header>
    </>
  );
}
