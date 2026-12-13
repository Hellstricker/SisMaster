import { useCallback, useEffect, useRef, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import { obterAssociacao } from '../../api/associacoes';
import {
  atualizarNoticia, criarNoticia, enviarCapa, obterNoticia, publicarNoticia, removerCapa,
} from '../../api/noticias';
import base from '../Fases/Fases.module.css';
import estilos from './EditarNoticia.module.css';

const TIPOS_CAPA = ['image/jpeg', 'image/png', 'image/webp'];
const MAX_CAPA = 2 * 1024 * 1024;

/**
 * Escrever e publicar uma notícia. O texto é HTML de um editor simples (negrito, itálico, título, listas e link); o servidor
 * limpa tudo o que não for isso antes de guardar. A capa é opcional: JPG, PNG ou WebP, até 2 MB.
 */
export default function EditarNoticia() {
  const { pedirTexto } = useDialogo();
  const { id, noticiaId } = useParams<{ id: string; noticiaId: string }>();
  const navigate = useNavigate();
  const nova = noticiaId === 'nova';
  const editor = useRef<HTMLDivElement>(null);
  const [nome, setNome] = useState('');
  const [titulo, setTitulo] = useState('');
  const [resumo, setResumo] = useState('');
  const [publicada, setPublicada] = useState(false);
  const [capaAtual, setCapaAtual] = useState<string | null>(null);
  const [capaNova, setCapaNova] = useState<File | null>(null);
  const [capaNovaUrl, setCapaNovaUrl] = useState<string | null>(null);
  const [removerCapaAtual, setRemoverCapaAtual] = useState(false);
  const [loading, setLoading] = useState(true);
  const [salvando, setSalvando] = useState(false);
  const [conteudoInicial, setConteudoInicial] = useState('');
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      setNome((await obterAssociacao(id)).nome);
      if (!nova && noticiaId) {
        const n = await obterNoticia(id, noticiaId);
        setTitulo(n.titulo);
        setResumo(n.resumo ?? '');
        setPublicada(n.publicada);
        setCapaAtual(n.capaEmDados);
        setConteudoInicial(n.conteudo);
      }
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a notícia.');
    } finally {
      setLoading(false);
    }
  }, [id, noticiaId, nova]);

  useEffect(() => { carregar(); }, [carregar]);

  // O editor só existe depois do carregamento: o texto entra nele quando ele aparece.
  useEffect(() => { if (!loading && editor.current) editor.current.innerHTML = conteudoInicial; }, [loading, conteudoInicial]);

  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 4000);
    return () => clearTimeout(t);
  }, [aviso]);

  useEffect(() => () => { if (capaNovaUrl) URL.revokeObjectURL(capaNovaUrl); }, [capaNovaUrl]);

  function comando(cmd: string, valor?: string) {
    editor.current?.focus();
    document.execCommand(cmd, false, valor);
  }

  async function inserirLink() {
    // O diálogo tira o foco do texto: guarda a seleção para aplicar o link no trecho certo.
    const sel = window.getSelection();
    const trecho = sel && sel.rangeCount > 0 ? sel.getRangeAt(0).cloneRange() : null;
    const endereco = await pedirTexto({ titulo: 'Inserir link', mensagem: 'Endereço do link (começa com https://)', rotulo: 'Endereço', confirmar: 'Inserir' });
    if (!endereco) return;
    editor.current?.focus();
    if (trecho) { const s = window.getSelection(); s?.removeAllRanges(); s?.addRange(trecho); }
    comando('createLink', endereco.trim());
  }

  // Colar sempre como texto simples: não traz cores, fontes nem estilos de outro site.
  function colar(e: React.ClipboardEvent<HTMLDivElement>) {
    e.preventDefault();
    document.execCommand('insertText', false, e.clipboardData.getData('text/plain'));
  }

  function escolherCapa(e: React.ChangeEvent<HTMLInputElement>) {
    const arquivo = e.target.files?.[0];
    e.target.value = '';
    if (!arquivo) return;
    if (!TIPOS_CAPA.includes(arquivo.type)) { setErro('A imagem deve ser JPG, PNG ou WebP.'); return; }
    if (arquivo.size > MAX_CAPA) { setErro('A imagem deve ter até 2 MB.'); return; }
    setErro('');
    setCapaNova(arquivo);
    setCapaNovaUrl(URL.createObjectURL(arquivo));
    setRemoverCapaAtual(false);
  }

  function tirarCapa() {
    setCapaNova(null);
    setCapaNovaUrl(null);
    setRemoverCapaAtual(capaAtual !== null);
  }

  /** Grava (cria ou atualiza), cuida da capa e devolve o id da notícia. */
  async function gravar(): Promise<string | null> {
    if (!id) return null;
    const dados = { titulo, resumo, conteudo: editor.current?.innerHTML ?? '' };
    const idDaNoticia = nova ? await criarNoticia(id, dados) : (await atualizarNoticia(id, noticiaId!, dados), noticiaId!);
    if (capaNova) await enviarCapa(id, idDaNoticia, capaNova);
    else if (removerCapaAtual) await removerCapa(id, idDaNoticia);
    return idDaNoticia;
  }

  async function salvar(publicar: boolean) {
    setSalvando(true);
    setErro('');
    try {
      const idDaNoticia = await gravar();
      if (idDaNoticia && publicar) await publicarNoticia(id!, idDaNoticia);
      if (nova && idDaNoticia) {
        navigate(`/associacoes/${id}/noticias/${idDaNoticia}`, { replace: true });
        return;
      }
      setCapaNova(null);
      setCapaNovaUrl(null);
      setRemoverCapaAtual(false);
      setAviso(publicar ? 'Notícia publicada no site.' : 'Rascunho salvo.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  const capaMostrada = capaNovaUrl ?? (removerCapaAtual ? null : capaAtual);

  if (loading) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/noticias`)}>‹ Notícias de {nome || 'a associação'}</button>
      </p>
      <h1 className={base.titulo}>{nova ? 'Nova notícia' : 'Editar notícia'}</h1>
      {!nova && (
        <p className={base.sub}>
          Situação: <b>{publicada ? 'publicada no site' : 'rascunho (não aparece no site)'}</b>. Alterações numa notícia publicada aparecem no site ao salvar.
        </p>
      )}

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <section className={base.card} style={{ marginBottom: 14 }}>
        <div className={base.field}>
          <label htmlFor="nt-titulo">Título</label>
          <input id="nt-titulo" className={base.input} maxLength={150} value={titulo} onChange={e => setTitulo(e.target.value)} />
        </div>
        <div className={base.field}>
          <label htmlFor="nt-resumo">Resumo <small>(aparece na lista e na página inicial)</small></label>
          <input id="nt-resumo" className={base.input} maxLength={250} value={resumo} onChange={e => setResumo(e.target.value)} />
        </div>

        <div className={base.field}>
          <label>Imagem de capa <small>(opcional)</small></label>
          {capaMostrada && <img src={capaMostrada} alt="Capa da notícia" className={estilos.capa} />}
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <label className={`${base.btnSecondary} ${base.btnSm}`} style={{ cursor: 'pointer' }}>
              {capaMostrada ? 'Trocar imagem…' : 'Escolher imagem…'}
              <input type="file" accept="image/jpeg,image/png,image/webp" onChange={escolherCapa} style={{ display: 'none' }} />
            </label>
            {capaMostrada && <button type="button" className={`${base.btnSecondary} ${base.btnSm}`} onClick={tirarCapa}>Remover imagem</button>}
            <small className={base.dica}>JPG, PNG ou WebP, até 2 MB. Ela é enviada ao salvar.</small>
          </div>
        </div>

        <div className={base.field}>
          <label id="nt-texto-rotulo">Texto</label>
          <div className={estilos.barra} role="toolbar" aria-label="Formatação">
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('bold')} aria-label="Negrito"><b>N</b></button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('italic')} aria-label="Itálico"><i>I</i></button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('formatBlock', '<h3>')}>Título</button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('formatBlock', '<p>')}>Parágrafo</button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('insertUnorderedList')}>• Lista</button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('insertOrderedList')}>1. Lista</button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={inserirLink}>Link</button>
            <button type="button" onMouseDown={e => e.preventDefault()} onClick={() => comando('unlink')}>Tirar link</button>
          </div>
          <div ref={editor} className={estilos.editor} contentEditable suppressContentEditableWarning role="textbox" aria-multiline="true"
            aria-labelledby="nt-texto-rotulo" onPaste={colar} />
          <small className={base.dica}>Fica só negrito, itálico, título, listas e links. O que for colado entra como texto simples.</small>
        </div>

        <div className={base.modalFooter}>
          <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/noticias`)} disabled={salvando}>Voltar</button>
          <button className={base.btnSecondary} onClick={() => salvar(false)} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar rascunho'}</button>
          {!publicada && <button className={base.btnPrimary} onClick={() => salvar(true)} disabled={salvando}>Salvar e publicar</button>}
        </div>
      </section>

      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
