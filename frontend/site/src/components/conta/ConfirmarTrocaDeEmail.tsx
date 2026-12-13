'use client';

import Link from 'next/link';
import { useEffect, useRef, useState } from 'react';
import { enviarParaIdentidade, sair } from '@/lib/sessao';

/** Abre o link enviado ao e-mail NOVO: conclui a troca. A sessão atual termina e a pessoa entra de novo com o e-mail novo. */
export default function ConfirmarTrocaDeEmail({ conta, email, token }: { conta: string | null; email: string | null; token: string | null }) {
  const [estado, setEstado] = useState<'confirmando' | 'ok' | 'invalido'>('confirmando');
  const [texto, setTexto] = useState('');
  const feito = useRef(false);

  useEffect(() => {
    if (feito.current) return;   // o link é de uso único
    feito.current = true;
    if (!conta || !token) { setEstado('invalido'); setTexto('Este link é inválido ou já venceu. Faça um novo pedido em Minha conta.'); return; }
    enviarParaIdentidade<{ mensagem: string }>('trocar-email/confirmar', { id: conta, novoEmail: email ?? undefined, token }).then(r => {
      if (!r.ok) { setTexto(r.erro); setEstado('invalido'); return; }
      sair();
      setEstado('ok');
    });
  }, [conta, email, token]);   // "email" só existe em links antigos, já enviados

  if (estado === 'confirmando') return <div className="card conta centro"><p>Confirmando o novo e-mail…</p></div>;
  if (estado === 'ok') {
    return (
      <div className="card conta centro">
        <div className="icone" aria-hidden="true">✅</div>
        <h1>E-mail alterado</h1>
        <p>Entre de novo com o novo e-mail e a mesma senha.</p>
        <Link className="btn primary block" href="/entrar?aba=entrar">Entrar</Link>
      </div>
    );
  }
  return (
    <div className="card conta centro">
      <div className="icone" aria-hidden="true">⏳</div>
      <h1>Link inválido ou vencido</h1>
      <p className="aviso bad" role="alert">{texto}</p>
      <Link className="btn primary block" href="/minha-conta">Ir para Minha conta</Link>
    </div>
  );
}
