import { useEffect } from 'react';

const FOCAVEL = 'a[href],button:not([disabled]),input:not([disabled]):not([type=hidden]),select:not([disabled]),textarea:not([disabled]),[tabindex]:not([tabindex="-1"])';

const ehFundo = (el: Element) => {
  if (!(el instanceof HTMLElement)) return false;
  if (el.hasAttribute('data-dialogo')) return false;
  const cls = typeof el.className === 'string' ? el.className : '';
  if (!/(^|[_\s-])(overlay|backdrop)([_\s-]|$)/i.test(cls)) return false;
  return getComputedStyle(el).position === 'fixed';
};

/**
 * As janelas (modais) do sistema foram feitas uma a uma, sem os atributos de acessibilidade. Este componente, montado uma vez,
 * dá a todas: papel de diálogo com título, foco dentro da janela ao abrir (e de volta a quem abriu ao fechar) e Esc para fechar.
 * Esc "clica" no fundo da janela, o mesmo caminho que o clique fora dela, então janelas que não fecham por clique fora também não fecham por Esc.
 */
export default function JanelasAcessiveis() {
  useEffect(() => {
    let contador = 0;
    const abertas = new Map<HTMLElement, HTMLElement | null>();

    const preparar = (fundo: HTMLElement) => {
      if (abertas.has(fundo)) return;
      abertas.set(fundo, document.activeElement as HTMLElement | null);
      const caixa = (fundo.firstElementChild as HTMLElement | null) ?? fundo;
      if (!caixa.getAttribute('role')) {
        caixa.setAttribute('role', 'dialog');
        caixa.setAttribute('aria-modal', 'true');
        const titulo = caixa.querySelector('h1,h2,h3');
        if (titulo && !caixa.getAttribute('aria-label') && !caixa.getAttribute('aria-labelledby')) {
          if (!titulo.id) titulo.id = `janela-titulo-${++contador}`;
          caixa.setAttribute('aria-labelledby', titulo.id);
        }
      }
      if (!caixa.contains(document.activeElement)) {
        const primeiro = caixa.querySelector<HTMLElement>('input:not([type=hidden]),select,textarea') ?? caixa.querySelector<HTMLElement>(FOCAVEL);
        (primeiro ?? caixa).focus?.({ preventScroll: true });
      }
    };

    const varrer = () => {
      const atuais = new Set<HTMLElement>();
      document.querySelectorAll<HTMLElement>('[class*="overlay"],[class*="backdrop"]').forEach(el => { if (ehFundo(el)) { atuais.add(el); preparar(el); } });
      for (const [fundo, quemAbriu] of [...abertas]) {
        if (!atuais.has(fundo)) {
          abertas.delete(fundo);
          if (quemAbriu && document.contains(quemAbriu)) quemAbriu.focus?.({ preventScroll: true });
        }
      }
    };

    const olho = new MutationObserver(varrer);
    olho.observe(document.body, { childList: true, subtree: true });
    varrer();

    const tecla = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || e.defaultPrevented) return;
      const topo = [...abertas.keys()].pop();
      if (!topo) return;
      e.preventDefault();
      topo.click();
    };
    document.addEventListener('keydown', tecla);
    return () => { olho.disconnect(); document.removeEventListener('keydown', tecla); };
  }, []);

  return null;
}
