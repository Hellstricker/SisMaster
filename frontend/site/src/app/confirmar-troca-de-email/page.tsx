import type { Metadata } from 'next';
import ConfirmarTrocaDeEmail from '@/components/conta/ConfirmarTrocaDeEmail';

export const metadata: Metadata = { title: 'Confirmar novo e-mail' };

export default async function Pagina({ searchParams }: { searchParams: Promise<{ u?: string; email?: string; token?: string }> }) {
  const { u, email, token } = await searchParams;
  return (
    <main className="wrap">
      <ConfirmarTrocaDeEmail conta={u ?? null} email={email ?? null} token={token ?? null} />
    </main>
  );
}
