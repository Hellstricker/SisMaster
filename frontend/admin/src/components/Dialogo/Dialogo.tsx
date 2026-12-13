import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import styles from './Dialogo.module.css';

export interface OpcoesDeConfirmacao {
  titulo?: string;
  /** Texto da pergunta; quebras de linha são mantidas. */
  mensagem: string;
  confirmar?: string;
  cancelar?: string;
  /** Ação difícil de desfazer: o botão de confirmar fica em vermelho. */
  perigo?: boolean;
}

export interface OpcoesDeTexto {
  titulo?: string;
  mensagem: string;
  rotulo?: string;
  confirmar?: string;
  /** Se verdadeiro, aceita vazio. */
  opcional?: boolean;
}

type Pedido =
  | { tipo: 'confirmar'; op: OpcoesDeConfirmacao; resolver: (v: boolean) => void }
  | { tipo: 'texto'; op: OpcoesDeTexto; resolver: (v: string | null) => void };

interface Api {
  confirmar: (op: string | OpcoesDeConfirmacao) => Promise<boolean>;
  pedirTexto: (op: string | OpcoesDeTexto) => Promise<string | null>;
}

const Contexto = createContext<Api | null>(null);

/** Confirmações e perguntas curtas dentro do próprio sistema (no lugar das caixas do navegador): têm título, Esc cancela, Enter confirma. */
export function useDialogo(): Api {
  const api = useContext(Contexto);
  if (!api) throw new Error('useDialogo fora do DialogoProvider');
  return api;
}

export function DialogoProvider({ children }: { children: ReactNode }) {
  const [pedido, setPedido] = useState<Pedido | null>(null);
  const [texto, setTexto] = useState('');
  const botao = useRef<HTMLButtonElement>(null);
  const campo = useRef<HTMLTextAreaElement>(null);
  const voltarFoco = useRef<HTMLElement | null>(null);

  const confirmar = useCallback((op: string | OpcoesDeConfirmacao) => new Promise<boolean>(resolver => {
    voltarFoco.current = document.activeElement as HTMLElement | null;
    setPedido({ tipo: 'confirmar', op: typeof op === 'string' ? { mensagem: op } : op, resolver });
  }), []);

  const pedirTexto = useCallback((op: string | OpcoesDeTexto) => new Promise<string | null>(resolver => {
    voltarFoco.current = document.activeElement as HTMLElement | null;
    setTexto('');
    setPedido({ tipo: 'texto', op: typeof op === 'string' ? { mensagem: op } : op, resolver });
  }), []);

  const fechar = useCallback((resultado: boolean | string | null) => {
    setPedido(p => {
      if (!p) return null;
      if (p.tipo === 'confirmar') p.resolver(resultado === true);
      else p.resolver(typeof resultado === 'string' ? resultado : null);
      return null;
    });
    setTimeout(() => voltarFoco.current?.focus?.(), 0);
  }, []);

  useEffect(() => {
    if (!pedido) return;
    (pedido.tipo === 'texto' ? campo.current : botao.current)?.focus();
    const tecla = (e: KeyboardEvent) => {
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); fechar(pedido.tipo === 'confirmar' ? false : null); }
    };
    document.addEventListener('keydown', tecla, true);
    return () => document.removeEventListener('keydown', tecla, true);
  }, [pedido, fechar]);

  const ehTexto = pedido?.tipo === 'texto';
  const podeConfirmarTexto = !ehTexto || texto.trim().length > 0 || (pedido?.tipo === 'texto' && pedido.op.opcional === true);

  return (
    <Contexto.Provider value={{ confirmar, pedirTexto }}>
      {children}
      {pedido && (
        <div className={styles.fundo} data-dialogo onClick={e => { if (e.target === e.currentTarget) fechar(pedido.tipo === 'confirmar' ? false : null); }}>
          <div className={styles.caixa} role={pedido.tipo === 'confirmar' && pedido.op.perigo ? 'alertdialog' : 'dialog'} aria-modal="true" aria-labelledby="dialogo-titulo" aria-describedby="dialogo-msg">
            <h2 id="dialogo-titulo" className={styles.titulo}>{pedido.op.titulo ?? (pedido.tipo === 'texto' ? 'Informe' : 'Confirmar')}</h2>
            <p id="dialogo-msg" className={styles.mensagem}>{pedido.op.mensagem}</p>
            {pedido.tipo === 'texto' && (
              <label className={styles.rotulo}>
                {pedido.op.rotulo ?? 'Motivo'}
                <textarea ref={campo} rows={3} value={texto} onChange={e => setTexto(e.target.value)} />
              </label>
            )}
            <div className={styles.acoes}>
              <button type="button" className={styles.cancelar} onClick={() => fechar(pedido.tipo === 'confirmar' ? false : null)}>
                {pedido.tipo === 'confirmar' ? pedido.op.cancelar ?? 'Cancelar' : 'Cancelar'}
              </button>
              <button
                ref={botao}
                type="button"
                className={pedido.tipo === 'confirmar' && pedido.op.perigo ? styles.perigo : styles.ok}
                disabled={!podeConfirmarTexto}
                onClick={() => fechar(pedido.tipo === 'confirmar' ? true : texto.trim())}
              >
                {pedido.op.confirmar ?? 'Confirmar'}
              </button>
            </div>
          </div>
        </div>
      )}
    </Contexto.Provider>
  );
}
