import type { Metadata } from 'next';
import RedefinirSenha from '@/components/conta/RedefinirSenha';

export const metadata: Metadata = { title: 'Nova senha' };

export default async function Pagina({ searchParams }: { searchParams: Promise<{ u?: string; email?: string; token?: string }> }) {
  const { u, email, token } = await searchParams;   // links novos levam o id da conta (u); os antigos, já enviados, o e-mail
  return <main className="wrap"><RedefinirSenha usuario={u ?? null} email={email ?? null} token={token ?? null} /></main>;
}
