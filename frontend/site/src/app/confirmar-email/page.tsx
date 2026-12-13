import type { Metadata } from 'next';
import ConfirmarEmail from '@/components/conta/ConfirmarEmail';

export const metadata: Metadata = { title: 'Confirmar e-mail' };

export default async function Pagina({ searchParams }: { searchParams: Promise<{ u?: string; email?: string; token?: string; voltar?: string }> }) {
  const { u, email, token, voltar } = await searchParams;   // links novos levam o id da conta (u); os antigos, já enviados, o e-mail
  return (
    <main className="wrap">
      <ConfirmarEmail usuario={u ?? null} email={email ?? null} token={token ?? null} voltar={voltar ?? null} />
    </main>
  );
}
