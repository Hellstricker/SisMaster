'use client';

import { usePathname } from 'next/navigation';
import { useEffect } from 'react';

/**
 * Contagem anônima de acessos ao site público. Avisa a API a cada página aberta, mandando só a sigla da associação e o caminho:
 * sem cookie, sem identificador guardado no navegador. Quem pediu para não ser rastreado (Do Not Track) não é contado.
 * A API só aceita páginas públicas de uma lista fixa; a área logada (Minha conta, inscrições) é ignorada lá.
 */
export default function ContadorDeVisitas({ sigla }: { sigla: string }) {
  const caminho = usePathname();
  useEffect(() => {
    if (!caminho || navigator.doNotTrack === '1') return;
    void fetch('/api/publico/visitas', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ sigla, caminho }),
      keepalive: true,
    }).catch(() => { /* contar visita nunca atrapalha a navegação */ });
  }, [caminho, sigla]);
  return null;
}
