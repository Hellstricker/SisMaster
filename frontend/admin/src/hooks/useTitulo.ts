import { useEffect } from 'react';

/** Título da aba do navegador: "Inscrições · Campeonato Baiano Master · SisMaster". Sem título, volta ao padrão da rota. */
export function useTitulo(...partes: (string | null | undefined | false)[]) {
  const texto = partes.filter(Boolean).join(' · ');
  useEffect(() => {
    if (!texto) return;
    document.title = `${texto} · SisMaster`;
  }, [texto]);
}
