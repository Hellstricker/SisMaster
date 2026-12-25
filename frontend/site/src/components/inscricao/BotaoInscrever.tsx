'use client';

import Link from 'next/link';
import { useEffect, useState } from 'react';
import type { MinhasInscricoes } from '@/lib/inscricao';
import { aoMudarSessao, chamarApi, lerSessao } from '@/lib/sessao';

/** O botão de inscrição de uma temporada: para quem já enviou a ficha, vira o atalho para acompanhá-la. */
export default function BotaoInscrever({ temporadaId }: { temporadaId: string }) {
  const [fichaId, setFichaId] = useState<string | null>(null);

  useEffect(() => {
    let vivo = true;
    const carregar = () => {
      if (!lerSessao()) { setFichaId(null); return; }
      void chamarApi<MinhasInscricoes>('GET', '/api/participante/inscricoes').then(r => {
        if (!vivo || !r.ok) return;
        // Ficha com todos os pedidos recusados não impede nova inscrição.
        const ficha = r.dados.inscricoes.find(i => i.temporadaId === temporadaId && i.situacao !== 'Recusada');
        setFichaId(ficha?.id ?? null);
      });
    };
    carregar();
    const parar = aoMudarSessao(carregar);
    return () => { vivo = false; if (typeof parar === 'function') parar(); };
  }, [temporadaId]);

  if (fichaId) return <Link className="btn" href={`/minhas-inscricoes/${fichaId}`} data-ja-inscrita="1">Inscrição enviada · acompanhar ›</Link>;
  return <Link className="btn primary" href={`/inscricao/${temporadaId}`}>Quero me inscrever</Link>;
}
