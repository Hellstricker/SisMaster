import { BASE, enviar, enviarComResposta, lerErro, obter } from './http';

export interface NoticiaResumo {
  id: string;
  titulo: string;
  resumo: string | null;
  publicada: boolean;
  publicadaEm: string | null;
  atualizadaEm: string;
  temCapa: boolean;
}

export interface NoticiaDetalhe {
  id: string;
  titulo: string;
  resumo: string | null;
  conteudo: string;
  publicada: boolean;
  publicadaEm: string | null;
  atualizadaEm: string;
  temCapa: boolean;
  /** Imagem de capa embutida (data URL); só a gestão a vê num rascunho. */
  capaEmDados: string | null;
}

export interface NoticiaDados { titulo: string; resumo: string; conteudo: string }

const raiz = (associacaoId: string) => `/api/associacoes/${associacaoId}/noticias`;

export const listarNoticias = (associacaoId: string) =>
  obter<NoticiaResumo[]>(raiz(associacaoId), 'Erro ao carregar as notícias');

export const obterNoticia = (associacaoId: string, id: string) =>
  obter<NoticiaDetalhe>(`${raiz(associacaoId)}/${id}`, 'Erro ao carregar a notícia');

export async function criarNoticia(associacaoId: string, d: NoticiaDados): Promise<string> {
  const r = await enviarComResposta<{ id: string } | { data: { id: string } }>('POST', raiz(associacaoId), d, 'Erro ao salvar a notícia');
  return 'data' in r ? r.data.id : r.id;
}

export const atualizarNoticia = (associacaoId: string, id: string, d: NoticiaDados) =>
  enviar('PUT', `${raiz(associacaoId)}/${id}`, d, 'Erro ao salvar a notícia');

export const publicarNoticia = (associacaoId: string, id: string) =>
  enviar('POST', `${raiz(associacaoId)}/${id}/publicar`, undefined, 'Erro ao publicar a notícia');

export const despublicarNoticia = (associacaoId: string, id: string) =>
  enviar('POST', `${raiz(associacaoId)}/${id}/despublicar`, undefined, 'Erro ao despublicar a notícia');

export const excluirNoticia = (associacaoId: string, id: string) =>
  enviar('DELETE', `${raiz(associacaoId)}/${id}`, undefined, 'Erro ao excluir a notícia');

export const removerCapa = (associacaoId: string, id: string) =>
  enviar('DELETE', `${raiz(associacaoId)}/${id}/capa`, undefined, 'Erro ao remover a imagem');

export async function enviarCapa(associacaoId: string, id: string, arquivo: File): Promise<void> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  // Sem Content-Type: o navegador monta o multipart com o limite certo.
  const res = await fetch(`${BASE}${raiz(associacaoId)}/${id}/capa`, { method: 'PUT', body: form });
  if (!res.ok) throw await lerErro(res, 'Erro ao enviar a imagem');
}
