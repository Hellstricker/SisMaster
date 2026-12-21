import type { Metadata } from 'next';
import Link from 'next/link';
import './globals.css';
import Cabecalho from '@/components/Cabecalho';
import GuardaDeAceite from '@/components/conta/GuardaDeAceite';
import ContadorDeVisitas from '@/components/ContadorDeVisitas';
import { obterAssociacao, obterLegal } from '@/lib/api';

export const dynamic = 'force-dynamic'; // os dados vêm da API em tempo de acesso, não do build

export async function generateMetadata(): Promise<Metadata> {
  const a = await obterAssociacao();
  return {
    title: { default: a ? `${a.sigla} — ${a.nome}` : 'SisMaster', template: `%s · ${a?.sigla ?? 'SisMaster'}` },
    description: a ? `Site oficial da ${a.nome}: inscrições, jogos e resultados.` : 'Basquete Master: inscrições, jogos e resultados.',
  };
}

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const [a, legal] = await Promise.all([obterAssociacao(), obterLegal()]);
  const sigla = a?.sigla ?? 'SisMaster';
  return (
    <html lang="pt-BR">
      <body>
        <Cabecalho sigla={sigla} />
        <GuardaDeAceite versao={legal.versao} resumo={legal.resumo} />
        {a && <ContadorDeVisitas sigla={a.sigla} />}
        {children}
        <footer className="rodape">
          <div className="wrap">
            <span>{a ? `${a.nome} · ${a.uf}` : 'SisMaster'}</span>
            <span>
              <Link href="/privacidade">Privacidade</Link> · <Link href="/termos">Termos de uso</Link> · <a href="/admin/">Gestão</a> · <a href="/arbitros/">Árbitros</a>
            </span>
          </div>
        </footer>
      </body>
    </html>
  );
}
