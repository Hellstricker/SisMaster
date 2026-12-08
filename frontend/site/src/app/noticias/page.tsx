import type { Metadata } from 'next';
import Link from 'next/link';
import { capaDaNoticia, dataBr, obterNoticias } from '@/lib/api';

export const metadata: Metadata = { title: 'Notícias' };

export default async function Noticias() {
  const noticias = await obterNoticias(50);
  return (
    <main className="wrap">
      <h1>Notícias</h1>
      <p className="sub">Novidades da associação.</p>
      {noticias === null && <p className="aviso" role="status">Não foi possível carregar as notícias agora. Tente de novo em instantes.</p>}
      {noticias && noticias.length === 0 && <p className="muted">Ainda não há notícias publicadas.</p>}
      {noticias && noticias.length > 0 && (
        <div className="grid g2">
          {noticias.map(n => (
            <Link key={n.id} href={`/noticias/${n.id}`} className="card noticia">
              {n.temCapa && /* eslint-disable-next-line @next/next/no-img-element */ <img src={capaDaNoticia(n)} alt="" loading="lazy" />}
              <span className="muted small">{dataBr(n.publicadaEm)}</span>
              <h3>{n.titulo}</h3>
              {n.resumo && <p className="muted" style={{ margin: 0 }}>{n.resumo}</p>}
            </Link>
          ))}
        </div>
      )}
    </main>
  );
}
