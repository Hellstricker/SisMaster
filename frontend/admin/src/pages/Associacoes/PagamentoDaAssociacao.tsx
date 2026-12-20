import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  ROTULOS_CHAVE_PIX, type TipoDeChavePix, obterAssociacao, obterPagamentoDaAssociacao, salvarPagamentoDaAssociacao,
} from '../../api/associacoes';
import PagamentoOnlineDaAssociacao from './PagamentoOnlineDaAssociacao';
import ProvedorDePagamentoDaAssociacao from './ProvedorDePagamentoDaAssociacao';
import base from '../Fases/Fases.module.css';

const TIPOS = Object.keys(ROTULOS_CHAVE_PIX) as TipoDeChavePix[];

/**
 * Dados para receber a taxa por Pix. A chave é da associação e entra em todas as mensagens de pagamento (e-mail e WhatsApp);
 * sem chave, a mensagem sai sem a parte do Pix. A baixa do pagamento continua manual.
 */
export default function PagamentoDaAssociacao() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [tipo, setTipo] = useState<TipoDeChavePix>('Cnpj');
  const [chave, setChave] = useState('');
  const [favorecido, setFavorecido] = useState('');
  const [banco, setBanco] = useState('');
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [versaoDoProvedor, setVersaoDoProvedor] = useState(0);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      const [a, p] = await Promise.all([obterAssociacao(id), obterPagamentoDaAssociacao(id)]);
      setNome(a.nome);
      setTipo(p.tipo ?? 'Cnpj');
      setChave(p.chave ?? '');
      setFavorecido(p.favorecido ?? '');
      setBanco(p.banco ?? '');
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os dados de pagamento.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  async function salvar() {
    if (!id) return;
    setSalvando(true);
    setErro('');
    try {
      const semChave = chave.trim() === '';
      await salvarPagamentoDaAssociacao(id, { tipo: semChave ? null : tipo, chave: semChave ? null : chave.trim(), favorecido: semChave ? null : favorecido.trim() || null, banco: semChave ? null : banco.trim() || null });
      setAviso(semChave ? 'Pix removido: as mensagens saem sem a chave.' : 'Dados de pagamento salvos.');
      if (semChave) { setFavorecido(''); setBanco(''); }
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ {nome || 'Associação'}</button>
      </p>
      <h1 className={base.titulo}>Pagamento da associação</h1>
      <p className={base.sub}>
        A chave Pix da associação aparece em todas as mensagens de pagamento (e-mail e WhatsApp). Quem paga envia o comprovante à diretoria,
        e a baixa continua manual (Registrar taxa / saldo).
      </p>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <section className={base.card}>
        <div className={base.field}>
          <label htmlFor="pix-tipo">Tipo da chave</label>
          <select id="pix-tipo" className={base.input} value={tipo} onChange={e => { setTipo(e.target.value as TipoDeChavePix); setErro(''); }}>
            {TIPOS.map(t => <option key={t} value={t}>{ROTULOS_CHAVE_PIX[t]}</option>)}
          </select>
        </div>
        <div className={base.field}>
          <label htmlFor="pix-chave">Chave Pix</label>
          <input id="pix-chave" className={base.input} maxLength={100} value={chave} onChange={e => { setChave(e.target.value); setErro(''); }} />
        </div>
        <div className={base.field}>
          <label htmlFor="pix-fav">Favorecido <small>(nome que aparece para quem paga)</small></label>
          <input id="pix-fav" className={base.input} maxLength={150} value={favorecido} onChange={e => setFavorecido(e.target.value)} />
        </div>
        <div className={base.field}>
          <label htmlFor="pix-banco">Banco <small>(onde a chave está cadastrada; aparece para quem paga)</small></label>
          <input id="pix-banco" className={base.input} maxLength={100} value={banco} onChange={e => setBanco(e.target.value)} />
        </div>
        <p className={base.dica}>Deixe a chave em branco para remover o Pix: a mensagem sai sem essa parte.</p>
        <button className={base.btnPrimary} onClick={salvar} disabled={salvando} type="button">{salvando ? 'Salvando...' : 'Salvar'}</button>
      </section>
      {aviso && <div className={base.toast} role="status">{aviso}</div>}

      {id && <ProvedorDePagamentoDaAssociacao associacaoId={id} aoMudar={() => setVersaoDoProvedor(v => v + 1)} />}
      {id && <PagamentoOnlineDaAssociacao key={versaoDoProvedor} associacaoId={id} />}
    </div>
  );
}
