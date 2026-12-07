import { useSyncExternalStore } from 'react';

/** Largura máxima (px) considerada "celular". Mantenha igual aos `@media (max-width: …)` das telas que usam este hook. */
export const LARGURA_CELULAR = 700;
const CONSULTA = `(max-width: ${LARGURA_CELULAR}px)`;

function assinar(avisar: () => void) {
  const m = window.matchMedia(CONSULTA);
  m.addEventListener('change', avisar);
  return () => m.removeEventListener('change', avisar);
}

/** `true` enquanto a janela é estreita (celular). Acompanha rotação e redimensionamento. */
export function useCelular(): boolean {
  return useSyncExternalStore(assinar, () => window.matchMedia(CONSULTA).matches, () => false);
}
