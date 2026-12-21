import { useState, type FormEvent } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { destinoAposEntrar, useAuth } from '../../auth/AuthContext';
import { type Perfil, ROTULO_PERFIL, esqueciSenha } from '../../auth/sessao';
import { AREA_ARBITROS } from '../../utils/area';
import styles from './Acesso.module.css';

const DESCRICAO_DO_PERFIL: Record<Perfil, string> = {
  Administrador: 'Todas as associações e as configurações do sistema.',
  AdministradorDeAssociacao: AREA_ARBITROS ? 'Mesa e súmula com o poder de gestão.' : 'Só as associações a que você está vinculado.',
  Arbitro: 'Só súmula e mesa, sem poder de gestão.',
  Transmissao: 'Jogos do dia e faixa do placar.',
};

/** Tela 14 — login da gestão e da área do árbitro (mesma tela; o perfil decide para onde a pessoa vai). */
export default function Login() {
  const { usuario, entrar } = useAuth();
  const [busca] = useSearchParams();
  const navigate = useNavigate();
  const voltar = busca.get('voltar');

  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [ver, setVer] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState('');
  const [esqueci, setEsqueci] = useState(false);
  const [pedido, setPedido] = useState<'' | 'enviando' | 'enviado'>('');
  /** Conta com mais de um perfil nesta área: depois da senha a pessoa escolhe com qual entrar. */
  const [escolhas, setEscolhas] = useState<Perfil[] | null>(null);

  // já logado: segue para a área certa
  if (usuario) {
    const d = destinoAposEntrar(usuario, voltar);
    if (d.externo) { window.location.replace(d.caminho); return null; }
    return <Navigate to={d.caminho} replace />;
  }

  async function enviar(e: FormEvent, perfil?: Perfil) {
    e.preventDefault();
    setErro('');
    if (!/\S+@\S+\.\S+/.test(email)) { setErro('Informe um e-mail válido.'); return; }
    if (!senha) { setErro('Informe a senha.'); return; }
    setEnviando(true);
    try {
      const resposta = await entrar(email.trim(), senha, perfil);
      if ('escolher' in resposta) { setEscolhas(resposta.escolher); setEnviando(false); return; }
      const sessao = resposta;
      const d = destinoAposEntrar(sessao.usuario, voltar);
      if (d.externo) window.location.replace(d.caminho);
      else navigate(d.caminho, { replace: true });
    } catch (ex) {
      setErro(ex instanceof Error ? ex.message : 'Não foi possível entrar.');
      setEnviando(false);
    }
  }

  async function recuperar() {
    setErro('');
    if (!/\S+@\S+\.\S+/.test(email)) { setErro('Informe o seu e-mail acima para receber o link.'); return; }
    setPedido('enviando');
    try {
      await esqueciSenha(email.trim());
      setPedido('enviado');
    } catch (ex) {
      setPedido('');
      setErro(ex instanceof Error ? ex.message : 'Não foi possível enviar o pedido.');
    }
  }

  return (
    <div className={styles.centro}>
      <div className={styles.caixa}>
        <div className={styles.marca}>
          <b>SisMaster</b>
          <p>{AREA_ARBITROS ? 'Área do árbitro' : 'Gestão de campeonatos de basquete'}</p>
        </div>

        <div className={styles.card}>
          {voltar && !erro && <div className={`${styles.aviso} ${styles.info}`}>Entre para continuar.</div>}
          {erro && <div className={`${styles.aviso} ${styles.erro}`} role="alert">{erro}</div>}

          {escolhas ? (
            <div>
              <p className={styles.dica} style={{ marginTop: 0 }}>Entrar como…</p>
              <div className={styles.escolhas}>
                {escolhas.map(p => (
                  <button key={p} type="button" className={styles.escolha} disabled={enviando} onClick={e => void enviar(e, p)}>
                    <b>{ROTULO_PERFIL[p]}</b><small>{DESCRICAO_DO_PERFIL[p]}</small>
                  </button>
                ))}
              </div>
              <p className={styles.rodape}><a onClick={() => { setEscolhas(null); setSenha(''); setErro(''); }}>Voltar</a></p>
            </div>
          ) : (
          <form onSubmit={enviar} noValidate>
            <div className={styles.campo}>
              <label htmlFor="email">E-mail</label>
              <input id="email" type="email" autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} autoFocus />
            </div>
            <div className={styles.campo}>
              <label htmlFor="senha">Senha</label>
              <div className={styles.senha}>
                <input id="senha" type={ver ? 'text' : 'password'} autoComplete="current-password" value={senha} onChange={e => setSenha(e.target.value)} />
                <button type="button" onClick={() => setVer(v => !v)}>{ver ? 'Ocultar' : 'Mostrar'}</button>
              </div>
            </div>
            <button className={styles.botao} disabled={enviando}>{enviando ? 'Entrando…' : 'Entrar'}</button>
          </form>
          )}

          <p className={styles.rodape}><a onClick={() => { setEsqueci(true); setPedido(''); }}>Esqueci minha senha</a></p>
          {esqueci && (
            <div className={`${styles.aviso} ${styles.info}`} style={{ marginTop: 12, marginBottom: 0 }}>
              {pedido === 'enviado'
                ? 'Se o e-mail estiver cadastrado, enviamos um link para definir uma nova senha. Ele vale por 1 hora. Se não chegar, confira o spam e peça de novo depois de 10 minutos.'
                : (
                  <>
                    Informe o seu e-mail no campo acima e peça o link para criar uma nova senha. Ele chega por e-mail; a sua senha atual só muda quando você concluir o processo.
                    <div style={{ marginTop: 8 }}>
                      <button type="button" className={styles.botao} onClick={recuperar} disabled={pedido === 'enviando'}>
                        {pedido === 'enviando' ? 'Enviando…' : 'Enviar link por e-mail'}
                      </button>
                    </div>
                  </>
                )}
            </div>
          )}
        </div>
        {AREA_ARBITROS && <p className={styles.rodape}>Administrador? <a href="/admin/entrar">Entre pela gestão</a>.</p>}
      </div>
    </div>
  );
}
