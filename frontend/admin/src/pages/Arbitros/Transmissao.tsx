import { useCallback, useEffect, useState } from 'react';
import type { JogoDoArbitro } from '../../api/arbitros';
import { linkDaFaixa, listarJogosParaTransmissao } from '../../api/transmissao';
import base from '../Fases/Fases.module.css';

const horaCurta = (h: string | null) => (h ? h.slice(0, 5) : '');

/** Início do perfil Transmissão: jogos em andamento e do dia, com o link da faixa de placar para o OBS. Só leitura. */
export default function Transmissao() {
  const [jogos, setJogos] = useState<JogoDoArbitro[]>([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [copiado, setCopiado] = useState<string | null>(null);

  const carregar = useCallback(async () => {
    try {
      setErro('');
      setJogos((await listarJogosParaTransmissao()).jogos);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar os jogos.');
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
    const t = window.setInterval(() => void carregar(), 15000);   // jogos que começam aparecem sozinhos
    return () => window.clearInterval(t);
  }, [carregar]);

  async function copiar(sumulaId: string) {
    const link = linkDaFaixa(sumulaId);
    try { await navigator.clipboard.writeText(link); } catch { window.prompt('Copie o link:', link); }
    setCopiado(sumulaId);
    window.setTimeout(() => setCopiado(c => (c === sumulaId ? null : c)), 3000);
  }

  const aoVivo = jogos.filter(j => j.status === 'EmAndamento');
  const doDia = jogos.filter(j => j.status !== 'EmAndamento');

  const linha = (j: JogoDoArbitro) => (
    <div key={j.id} data-jogo={j.numero} style={{ display: 'grid', gridTemplateColumns: '1fr auto', gap: 10, alignItems: 'center', padding: '12px 0', borderBottom: '1px solid var(--border, #e2e8f0)' }}>
      <div>
        <b>{j.casa.texto} × {j.visitante.texto}</b>{' '}
        <span style={{ fontSize: 12 }}>{j.status === 'EmAndamento' ? '· ao vivo' : `· ${horaCurta(j.hora) || 'sem hora'}`}</span>
        <div style={{ fontSize: 12, opacity: .75 }}>
          {j.categoria.nome} · {j.fase.nome} · {j.etiqueta}{j.local ? ` · ${j.local.nome}` : ''}
        </div>
      </div>
      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        {j.sumula ? (
          <>
            <button className={base.btnPrimary} onClick={() => void copiar(j.sumula!.id)}>{copiado === j.sumula.id ? 'Link copiado' : 'Copiar link da faixa'}</button>
            <a className={base.btnSecondary} href={linkDaFaixa(j.sumula.id)} target="_blank" rel="noreferrer">Abrir faixa</a>
          </>
        ) : (
          <span style={{ fontSize: 12, opacity: .75 }}>Placar disponível quando a mesa preparar a súmula</span>
        )}
      </div>
    </div>
  );

  return (
    <div className={base.page}>
      <h1 className={base.titulo}>Transmissão</h1>
      <p>Cole o link da faixa na fonte <b>Navegador</b> do OBS. A faixa mostra placar, tempo, shot clock e faltas, com fundo transparente, e não pede login.</p>
      {erro && <p role="alert">{erro}</p>}
      {carregando && <p>Carregando...</p>}
      {!carregando && !erro && jogos.length === 0 && <p>Nenhum jogo em andamento agora nem agendado para hoje. Quando a mesa iniciar um jogo, ele aparece aqui sozinho.</p>}
      {aoVivo.length > 0 && <><h2>Em andamento</h2>{aoVivo.map(linha)}</>}
      {doDia.length > 0 && <><h2>Agendados para hoje</h2>{doDia.map(linha)}</>}
    </div>
  );
}
