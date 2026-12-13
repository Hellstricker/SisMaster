import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import {
  aprovarPedidoDeCorrecao, listarPedidosDeCorrecao, recusarPedidoDeCorrecao,
  type CampoDoPedido, type FilaDePedidos, type PedidoDeCorrecao, type SituacaoDoPedido,
} from '../../api/pedidosDeCorrecao';
import { formatarData } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const ROTULO_CAMPO: Record<CampoDoPedido, string> = { Nome: 'Nome', Nascimento: 'Data de nascimento', Sexo: 'Sexo' };
const ABAS: { id: SituacaoDoPedido; nome: string }[] = [{ id: 'EmAnalise', nome: 'Em análise' }, { id: 'Aprovado', nome: 'Aprovados' }, { id: 'Recusado', nome: 'Recusados' }];
const legivel = (campo: CampoDoPedido, v: string) => (campo === 'Nascimento' ? formatarData(v) : v);

/** Pedidos de correção de nome, nascimento e sexo feitos pelas próprias pessoas: a diretoria da associação aprova ou recusa. */
export default function PedidosDeCorrecao() {
  const { confirmar } = useDialogo();
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [aba, setAba] = useState<SituacaoDoPedido>('EmAnalise');
  const [fila, setFila] = useState<FilaDePedidos | null>(null);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [recusando, setRecusando] = useState<string | null>(null);
  const [motivo, setMotivo] = useState('');
  const [ocupado, setOcupado] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) return;
    try { setFila(await listarPedidosDeCorrecao(id, aba)); setErro(''); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível carregar os pedidos.'); }
  }, [id, aba]);
  useEffect(() => { void carregar(); }, [carregar]);

  async function aprovar(p: PedidoDeCorrecao) {
    if (!id) return;
    if (p.foraDeCategoria && !(await confirmar({ titulo: 'Aprovar correção', mensagem: `Atenção: ${p.impacto.join(' ')}\n\nA inscrição NÃO é desfeita sozinha. Aprovar mesmo assim?`, confirmar: 'Aprovar mesmo assim' }))) return;
    setOcupado(true); setErro(''); setAviso('');
    try {
      await aprovarPedidoDeCorrecao(id, p.id, p.foraDeCategoria);
      setAviso(`Pedido de ${p.pessoa} aprovado. A pessoa foi avisada por e-mail.`);
      await carregar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível aprovar.'); }
    finally { setOcupado(false); }
  }

  async function recusar(p: PedidoDeCorrecao) {
    if (!id) return;
    if (!motivo.trim()) { setErro('Informe o motivo da recusa: a pessoa vai ler.'); return; }
    setOcupado(true); setErro(''); setAviso('');
    try {
      await recusarPedidoDeCorrecao(id, p.id, motivo.trim());
      setRecusando(null); setMotivo('');
      setAviso(`Pedido de ${p.pessoa} recusado. A pessoa foi avisada por e-mail.`);
      await carregar();
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível recusar.'); }
    finally { setOcupado(false); }
  }

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}`)}>‹ Associação</button>
      </p>
      <h1 className={base.titulo}>Pedidos de correção</h1>
      <p className={base.sub}>Nome, data de nascimento e sexo definem a categoria, por isso a pessoa só pede e a diretoria decide. O CPF não entra aqui (só o Administrador corrige).</p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      {aviso && <p className={base.info} role="status">{aviso}</p>}

      <div className={base.toolbar}>
        {ABAS.map(a => {
          const n = fila ? (a.id === 'EmAnalise' ? fila.contagem.emAnalise : a.id === 'Aprovado' ? fila.contagem.aprovados : fila.contagem.recusados) : 0;
          return <button key={a.id} className={aba === a.id ? base.btnPrimary : base.btnSecondary} onClick={() => setAba(a.id)}>{a.nome} ({n})</button>;
        })}
      </div>

      {!fila ? <p className={base.info}>Carregando...</p> : fila.pedidos.length === 0 ? (
        <div className={base.vazio}>Nenhum pedido {aba === 'EmAnalise' ? 'em análise' : aba === 'Aprovado' ? 'aprovado' : 'recusado'}.</div>
      ) : fila.pedidos.map(p => (
        <section key={p.id} className={base.card} data-pedido={p.pessoa}>
          <div className={base.topo}>
            <b>{p.pessoa}</b><span className={base.chip}>{p.cpfMascarado}</span>
            <span className={base.chip}>{ROTULO_CAMPO[p.campo]}: {legivel(p.campo, p.valorAtual)} → <b>{legivel(p.campo, p.valorNovo)}</b></span>
            {p.criadoEm && <span className={base.chip}>pedido em {formatarData(p.criadoEm.slice(0, 10))}</span>}
          </div>
          <p style={{ margin: '8px 0' }}><b>Motivo:</b> {p.motivo}</p>
          {p.situacao === 'EmAnalise' ? (
            <>
              {p.impacto.map((linha, i) => (
                <p key={i} className={p.foraDeCategoria ? base.erroGlobal : base.info} style={{ margin: '4px 0' }}>{p.foraDeCategoria ? '⚠ ' : ''}{linha}</p>
              ))}
              {recusando === p.id ? (
                <div className={base.toolbar}>
                  <input className={base.input} style={{ flex: 1 }} placeholder="Motivo da recusa (a pessoa vai ler)" maxLength={300} aria-label="Motivo da recusa" value={motivo} onChange={e => setMotivo(e.target.value)} />
                  <button className={`${base.btnPrimary} ${base.btnSm}`} disabled={ocupado} onClick={() => void recusar(p)}>Confirmar recusa</button>
                  <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => { setRecusando(null); setMotivo(''); }}>Cancelar</button>
                </div>
              ) : (
                <div className={base.toolbar}>
                  <button className={`${base.btnPrimary} ${base.btnSm}`} disabled={ocupado} onClick={() => void aprovar(p)}>Aprovar</button>
                  <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} disabled={ocupado} onClick={() => { setRecusando(p.id); setMotivo(''); }}>Recusar</button>
                </div>
              )}
            </>
          ) : (
            <p className={base.info} style={{ margin: '4px 0' }}>
              {p.situacao === 'Aprovado' ? 'Aprovado' : 'Recusado'}{p.decididoEm ? ` em ${formatarData(p.decididoEm.slice(0, 10))}` : ''}{p.decididoPor ? ` por ${p.decididoPor}` : ''}
              {p.motivoDaDecisao ? ` · ${p.motivoDaDecisao}` : ''}
            </p>
          )}
        </section>
      ))}
    </div>
  );
}
