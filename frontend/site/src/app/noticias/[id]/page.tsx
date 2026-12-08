import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';
import { capaDaNoticia, dataBr, obterNoticia } from '@/lib/api';

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const n = await obterNoticia((await params).id);
  return { title: n ? n.titulo : 'Notícia', description: n?.resumo ?? undefined };
}

export default async function Noticia({ params }: { params: Promise<{ id: string }> }) {
  const n = await obterNoticia((await params).id);
  if (!n) notFound();

  return (
    <main className="wrap">
      <p className="small muted" style={{ margin: '0 0 6px' }}><Link href="/noticias">Notícias</Link></p>
      <article className="noticia-texto">
        <h1>{n.titulo}</h1>
        <p className="sub">Publicada em {dataBr(n.publicadaEm)}</p>
        {n.temCapa && /* eslint-disable-next-line @next/next/no-img-element */ <img className="capa" src={capaDaNoticia(n)} alt="" />}
        {/* O servidor já limpou este HTML (só negrito, itálico, título, listas e links) antes de guardar. */}
        <div className="corpo" dangerouslySetInnerHTML={{ __html: n.conteudo }} />
      </article>
    </main>
  );
}
