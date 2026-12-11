import { useCallback, useEffect, useState } from 'react';
import { contasComFicha, corrigirEmailDaConta, listarContasDoSite, reenviarConfirmacao, type ContaDoSite, type ContasDoSite as Dados } from '../../api/contasDoSite';
import AbasDeUsuarios from '../../components/AbasDeUsuarios';
import { formatarDataHora } from '../../utils/formatacao';
import styles from '../Associacoes/ListaAssociacoes.module.css';

const data = (iso: string | null) => (iso ? formatarDataHora(iso) : '—');

/**
 * Contas do site (público) para o Administrador: quem criou conta, se confirmou o e-mail, último acesso, se já tem cadastro.
 * Para quem nunca confirmou: reenviar o link e corrigir o e-mail digitado errado. Só leitura no resto.
 */
export default function ContasDoSite() {
  const [dados, setDados] = useState<Dados | null>(null);
  const [comFicha, setComFicha] = useState<Set<string>>(new Set());
  const [soSemConfirmar, setSoSemConfirmar] = useState(true);
  const [busca, setBusca] = useState('');
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [corrigindo, setCorrigindo] = useState<ContaDoSite | null>(null);
  const [novoEmail, setNovoEmail] = useState('');
  const [erroForm, setErroForm] = useState('');
  const [ocupado, setOcupado] = useState(false);

  const carregar = useCallback(async () => {
    try {
      const d = await listarContasDoSite(soSemConfirmar);
      setDados(d);
      setComFicha(await contasComFicha(d.contas.filter(c => c.confirmada).map(c => c.id)));
      setErro('');
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'); }
  }, [soSemConfirmar]);
  useEffect(() => { void carregar(); }, [carregar]);

  async function reenviar(c: ContaDoSite) {
    setOcupado(true); setErro(''); setAviso('');
    try { await reenviarConfirmacao(c.id); setAviso(`Link reenviado para ${c.email}.`); await carregar(); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível reenviar.'); }
    finally { setOcupado(false); }
  }

  async function corrigir() {
    if (!corrigindo) return;
    if (!/^\S+@\S+\.\S+$/.test(novoEmail.trim())) return setErroForm('Informe um e-mail válido.');
    setOcupado(true); setErroForm('');
    try {
      await corrigirEmailDaConta(corrigindo.id, novoEmail.trim());
      setAviso(`E-mail de ${corrigindo.nome} corrigido e link enviado para o endereço novo.`);
      setCorrigindo(null); setNovoEmail('');
      await carregar();
    } catch (e) { setErroForm(e instanceof Error ? e.message : 'Não foi possível corrigir.'); }
    finally { setOcupado(false); }
  }

  const q = busca.trim().toLowerCase();
  const visiveis = (dados?.contas ?? []).filter(c => !q || c.nome.toLowerCase().includes(q) || c.email.toLowerCase().includes(q));

  return (
    <div className={styles.page}>
      <div className={styles.topbar}><div className={styles.titulo}>Contas do site{dados && <span className={styles.badge}>{visiveis.length}</span>}</div></div>
      <AbasDeUsuarios ativa="site" />
      <p className={styles.info}>Contas criadas pelo público no site. As que nunca confirmaram o e-mail não têm ficha nem inscrição e são apagadas sozinhas em 7 dias. Os e-mails aparecem com o meio escondido.</p>
      {dados && (
        <div className={styles.searchRow}>
          <span className={styles.badge}>Sem confirmar: {dados.resumo.semConfirmar}</span>
          <span className={styles.badge}>Há mais de 1 dia: {dados.resumo.maisDeUmDia}</span>
          <span className={styles.badge}>Vencem em até 2 dias: {dados.resumo.vencemEmBreve}</span>
        </div>
      )}
      <div className={styles.searchRow}>
        <input className={styles.input} placeholder="Buscar por nome ou e-mail..." value={busca} onChange={e => setBusca(e.target.value)} />
        <select className={styles.select} value={soSemConfirmar ? 'sem' : 'todas'} onChange={e => setSoSemConfirmar(e.target.value === 'sem')} aria-label="Filtro">
          <option value="sem">Só sem confirmar</option>
          <option value="todas">Todas as contas</option>
        </select>
      </div>
      {aviso && <p className={styles.info} role="status">{aviso}</p>}
      {erro && <p className={styles.erroGlobal} role="alert">{erro}</p>}
      {dados && visiveis.length === 0 && !erro && <p className={styles.empty}>Nenhuma conta encontrada.</p>}

      <div className={styles.list}>
        {visiveis.map(c => (
          <div key={c.id} className={styles.card} data-conta={c.nome}>
            <div className={styles.cardInfo}>
              <div className={styles.cardNome}>{c.nome || '(sem nome)'}</div>
              <div className={styles.cardMeta}>
                <span>{c.email}</span>
                {c.dominioSuspeito && <span className={`${styles.pill} ${styles.pillInativa}`}>domínio suspeito</span>}
                <span>criada em {data(c.criadaEm)}</span>
                <span>último acesso: {data(c.ultimoAcesso)}</span>
                {c.confirmada
                  ? <span>{comFicha.has(c.id) ? 'tem ficha' : 'sem ficha'}{c.termosVersao ? ` · termos ${c.termosVersao}` : ''}</span>
                  : <span>último link: {data(c.ultimoLink)} · apagada em {data(c.apagadaEm)}</span>}
              </div>
            </div>
            <span className={`${styles.pill} ${c.desativada ? styles.pillInativa : c.confirmada ? styles.pillAtiva : styles.pillInativa}`}>
              {c.desativada ? 'Desativada' : c.confirmada ? 'Confirmada' : 'Sem confirmar'}
            </span>
            {!c.confirmada && (
              <div>
                <button className={styles.btnToggle} disabled={ocupado} onClick={() => { setCorrigindo(c); setNovoEmail(''); setErroForm(''); }}>Corrigir e-mail</button>{' '}
                <button className={styles.btnToggle} disabled={ocupado} onClick={() => void reenviar(c)}>Reenviar link</button>
              </div>
            )}
          </div>
        ))}
      </div>

      {corrigindo && (
        <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget && !ocupado) setCorrigindo(null); }}>
          <div className={styles.modal}>
            <h2 className={styles.modalTitulo}>Corrigir e-mail de {corrigindo.nome}</h2>
            <p className={styles.info}>Atual: {corrigindo.email}. O link de confirmação (vale 24 horas) vai para o endereço novo; o antigo não recebe nada.</p>
            <div className={styles.field}>
              <label htmlFor="ce-email">E-mail correto</label>
              <input id="ce-email" className={styles.input} type="email" value={novoEmail} onChange={e => setNovoEmail(e.target.value)} />
            </div>
            {erroForm && <p className={styles.erroGlobal} role="alert">{erroForm}</p>}
            <div className={styles.modalAcoes}>
              <button className={styles.btnSecondary} onClick={() => setCorrigindo(null)} disabled={ocupado}>Cancelar</button>
              <button className={styles.btnPrimary} onClick={() => void corrigir()} disabled={ocupado}>Corrigir e enviar link</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
