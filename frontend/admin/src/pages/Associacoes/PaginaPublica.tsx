import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { type PaginaPublicaDados, obterAssociacao, obterPaginaPublica, salvarPaginaPublica } from '../../api/associacoes';
import AoVivoNoSite from './AoVivoNoSite';
import base from '../Fases/Fases.module.css';

const VAZIA: PaginaPublicaDados = {
  missao: '', quemSomos: '', gestaoDaDiretoria: '', whatsapp: '', instagram: '', email: '', ondeJogamos: '',
  cnpj: '', endereco: '', encarregadoDeDados: '', emailPrivacidade: '', foroCidade: '',
};

/**
 * Página pública da associação: o que aparece no site em "A associação" e "Contato". Cada associação tem o seu conteúdo
 * (texto simples). Só o que estiver preenchido aparece; cargo sem nome fica guardado, mas não vai para o site.
 */
export default function PaginaPublica() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [dados, setDados] = useState<PaginaPublicaDados>(VAZIA);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [aviso, setAviso] = useState('');

  const carregar = useCallback(async () => {
    if (!id) return;
    try {
      setErro('');
      const [a, p] = await Promise.all([obterAssociacao(id), obterPaginaPublica(id)]);
      setNome(a.nome);
      setDados({
        missao: p.missao ?? '', quemSomos: p.quemSomos ?? '', gestaoDaDiretoria: p.gestaoDaDiretoria ?? '', whatsapp: p.whatsapp ?? '',
        instagram: p.instagram ?? '', email: p.email ?? '', ondeJogamos: p.ondeJogamos ?? '',
        cnpj: p.cnpj ?? '', endereco: p.endereco ?? '', encarregadoDeDados: p.encarregadoDeDados ?? '',
        emailPrivacidade: p.emailPrivacidade ?? '', foroCidade: p.foroCidade ?? '',
      });
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar a página.');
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

  const campo = (k: keyof PaginaPublicaDados, v: string) => setDados(d => ({ ...d, [k]: v }));

  async function salvar() {
    if (!id) return;
    setSalvando(true);
    setErro('');
    try {
      await salvarPaginaPublica(id, dados);
      setAviso('Página salva. Já está no site.');
      await carregar();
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
      <h1 className={base.titulo}>Página pública</h1>
      <p className={base.sub}>
        O que aparece no site em “A associação” e “Contato”. Só o que estiver preenchido aparece. Use texto simples (sem formatação).
      </p>

      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <section className={base.card} style={{ marginBottom: 14 }}>
        <h2 className={base.modalTitulo}>A associação</h2>
        <div className={base.field}>
          <label htmlFor="pp-missao">Missão <small>(frase curta)</small></label>
          <input id="pp-missao" className={base.input} maxLength={160} value={dados.missao} onChange={e => campo('missao', e.target.value)} />
        </div>
        <div className={base.field}>
          <label htmlFor="pp-quem">Quem somos</label>
          <textarea id="pp-quem" className={base.input} rows={7} maxLength={2000} value={dados.quemSomos} onChange={e => campo('quemSomos', e.target.value)} />
          <small className={base.dica}>Uma linha em branco separa os parágrafos. Até 2.000 caracteres ({dados.quemSomos.length}).</small>
        </div>
      </section>

      <section className={base.card} style={{ marginBottom: 14 }}>
        <h2 className={base.modalTitulo}>Diretoria</h2>
        <p className={base.dica}>Os cargos e os nomes da diretoria são cadastrados por período (Períodos › Diretoria). O site mostra a diretoria do período em andamento. Aqui fica só o texto da gestão.</p>
        <div className={base.field} style={{ maxWidth: 220 }}>
          <label htmlFor="pp-gestao">Gestão</label>
          <input id="pp-gestao" className={base.input} maxLength={30} placeholder="2025/2026" value={dados.gestaoDaDiretoria} onChange={e => campo('gestaoDaDiretoria', e.target.value)} />
        </div>
      </section>

      <section className={base.card} style={{ marginBottom: 14 }}>
        <h2 className={base.modalTitulo}>Contato</h2>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 12 }}>
          <div className={base.field}><label htmlFor="pp-whats">WhatsApp</label><input id="pp-whats" className={base.input} maxLength={30} placeholder="(71) 9 0000-0000" value={dados.whatsapp} onChange={e => campo('whatsapp', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-insta">Instagram</label><input id="pp-insta" className={base.input} maxLength={60} placeholder="@usuario" value={dados.instagram} onChange={e => campo('instagram', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-email">E-mail</label><input id="pp-email" type="email" className={base.input} maxLength={150} placeholder="contato@..." value={dados.email} onChange={e => campo('email', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-onde">Onde jogamos</label><input id="pp-onde" className={base.input} maxLength={150} placeholder="Ginásio, cidade/UF" value={dados.ondeJogamos} onChange={e => campo('ondeJogamos', e.target.value)} /></div>
        </div>
        <p className={base.dica}>Não coloque dados pessoais de atletas.</p>
      </section>

      <section className={base.card} style={{ marginBottom: 14 }}>
        <h2 className={base.modalTitulo}>Dados para a política de privacidade e os termos de uso</h2>
        <p className={base.dica} style={{ marginTop: 0 }}>
          Entram nas páginas públicas <b>/privacidade</b> e <b>/termos</b> do site. O que ficar em branco aparece como “a informar pela associação”.
        </p>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 12 }}>
          <div className={base.field}><label htmlFor="pp-cnpj">CNPJ</label><input id="pp-cnpj" className={base.input} maxLength={18} placeholder="00.000.000/0000-00" value={dados.cnpj} onChange={e => campo('cnpj', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-end">Endereço da sede</label><input id="pp-end" className={base.input} maxLength={200} value={dados.endereco} onChange={e => campo('endereco', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-enc">Encarregado de dados (nome)</label><input id="pp-enc" className={base.input} maxLength={100} value={dados.encarregadoDeDados} onChange={e => campo('encarregadoDeDados', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-priv">E-mail de privacidade</label><input id="pp-priv" type="email" className={base.input} maxLength={150} placeholder="privacidade@..." value={dados.emailPrivacidade} onChange={e => campo('emailPrivacidade', e.target.value)} /></div>
          <div className={base.field}><label htmlFor="pp-foro">Cidade do foro</label><input id="pp-foro" className={base.input} maxLength={100} placeholder="Salvador/BA" value={dados.foroCidade} onChange={e => campo('foroCidade', e.target.value)} /></div>
        </div>
      </section>

      {id && <AoVivoNoSite associacaoId={id} />}

      <div style={{ display: 'flex', gap: 8 }}>
        <button className={base.btnPrimary} onClick={salvar} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar e publicar'}</button>
      </div>
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </div>
  );
}
