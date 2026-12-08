import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import { type NoticiaResumo, despublicarNoticia, excluirNoticia, listarNoticias, publicarNoticia } from '../../api/noticias';
import { formatarData } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

/** Notícias da associação: lista com situação (rascunho ou publicada) e as ações de cada uma. */
export default function NoticiasAssociacao() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [lista, setLista] = useState<NoticiaResumo[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [excluir, setExcluir] = useState<NoticiaResumo | null>(null);

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const [a, n] = await Promise.all([obterAssociacao(id), listarNoticias(id)]);
      setNome(a.nome);
      setLista(n);
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar as notícias.');
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => { carregar(); }, [carregar]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 4000);
    return () => clearTimeout(t);
  }, [aviso]);

  async function alternar(n: NoticiaResumo) {
    if (!id) return;
    try {
      setErro('');
      if (n.publicada) await despublicarNoticia(id, n.id); else await publicarNoticia(id, n.id);
      setAviso(n.publicada ? 'A notícia voltou para rascunho.' : 'Notícia publicada no site.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível alterar a notícia.');
    }
  }

  async function confirmarExclusao() {
    if (!id || !excluir) return;
    try {
      await excluirNoticia(id, excluir.id);
      setExcluir(null);
      setAviso('Notícia excluída.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível excluir.');
      setExcluir(null);
    }
  }

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ {nome || 'Associação'}</button>
      </p>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
        <h1 className={base.titulo} style={{ margin: 0 }}>Notícias</h1>
        <button className={base.btnPrimary} onClick={() => navigate(`/associacoes/${id}/noticias/nova`)}>Nova notícia</button>
      </div>
      <p className={base.sub}>
        Rascunho não aparece no site. Despublicar tira a notícia do site sem apagar o texto.
      </p>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      {lista.length === 0 ? (
        <p className={base.vazio}>Nenhuma notícia ainda. Clique em “Nova notícia” para escrever a primeira.</p>
      ) : lista.map(n => (
        <section key={n.id} className={base.card} style={{ marginBottom: 10 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ flex: '1 1 260px', minWidth: 0 }}>
              <strong>{n.titulo}</strong>
              <div className={base.info} style={{ marginTop: 2 }}>
                <span className={`${base.status} ${n.publicada ? base.stEmAndamento : base.stPlanejada}`}>{n.publicada ? 'Publicada' : 'Rascunho'}</span>
                {' '}{n.publicadaEm ? `em ${formatarData(n.publicadaEm)}` : `editada em ${formatarData(n.atualizadaEm)}`}
                {n.temCapa ? ' · com capa' : ''}
              </div>
            </div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/associacoes/${id}/noticias/${n.id}`)}>Editar</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => alternar(n)}>{n.publicada ? 'Despublicar' : 'Publicar'}</button>
              <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => setExcluir(n)}>Excluir</button>
            </div>
          </div>
        </section>
      ))}

      {excluir && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setExcluir(null); }}>
          <div className={base.modal} style={{ maxWidth: 460 }}>
            <h2 className={base.modalTitulo}>Excluir notícia</h2>
            <p className={base.modalTexto}>“{excluir.titulo}” será apagada de vez, com a imagem de capa. Isso não pode ser desfeito. Para só tirar do site, use “Despublicar”.</p>
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setExcluir(null)}>Cancelar</button>
              <button className={`${base.btnPrimary} ${base.btnPerigoSolido}`} onClick={confirmarExclusao}>Excluir</button>
            </div>
          </div>
        </div>
      )}

      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
