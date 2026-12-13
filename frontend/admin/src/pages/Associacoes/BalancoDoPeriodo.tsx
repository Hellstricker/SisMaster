import { useCallback, useEffect, useState } from 'react';
import { useDialogo } from '../../components/Dialogo/Dialogo';
import { useNavigate, useParams } from 'react-router-dom';
import {
  type BalancoDoPeriodo, type CategoriaDeDespesa, type DespesaDoPeriodo, ROTULOS_DESPESA,
  abrirComprovanteDeDespesa, atualizarDespesa, fecharContasDoPeriodo, reabrirContasDoPeriodo, criarDespesa, enviarComprovanteDeDespesa, excluirComprovanteDeDespesa, excluirDespesa, obterBalancoDoPeriodo,
} from '../../api/periodos';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { formatarData, formatarMoeda, paraNumero } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

interface Formulario { id: string | null; data: string; descricao: string; categoria: CategoriaDeDespesa; valor: string; temporadaId: string; referencia: string }

const CATEGORIAS = Object.keys(ROTULOS_DESPESA) as CategoriaDeDespesa[];
const cel: React.CSSProperties = { padding: '8px 10px', borderTop: '1px solid var(--border)' };
const num: React.CSSProperties = { ...cel, textAlign: 'right', fontVariantNumeric: 'tabular-nums' };

function baixarCsv(b: BalancoDoPeriodo) {
  const linhas: string[][] = [
    ['Balanço', b.periodo.nome, `${formatarData(b.periodo.inicio)} a ${formatarData(b.periodo.fim)}`],
    [], ['Receitas'], ['Origem', 'Pagamentos', 'Valor'],
    ...b.receitas.map(r => [r.origem, String(r.pagamentos), r.valor.toFixed(2).replace('.', ',')]),
    ['Total de receitas', '', b.totalReceitas.toFixed(2).replace('.', ',')],
    [], ['Despesas'], ['Data', 'Descrição', 'Categoria', 'Campeonato', 'Referência', 'Valor'],
    ...b.despesas.map(d => [formatarData(d.data), d.descricao, ROTULOS_DESPESA[d.categoria], d.campeonato ?? '', d.referencia ?? '', d.valor.toFixed(2).replace('.', ',')]),
    ['Total de despesas', '', '', '', '', b.totalDespesas.toFixed(2).replace('.', ',')],
    [], ['Resultado', '', '', '', '', b.resultado.toFixed(2).replace('.', ',')],
  ];
  const texto = linhas.map(l => l.map(c => `"${c.replace(/"/g, '""')}"`).join(';')).join('\r\n');
  const url = URL.createObjectURL(new Blob(['﻿' + texto], { type: 'text/csv;charset=utf-8' }));
  const a = document.createElement('a');
  a.href = url; a.download = `balanco-${b.periodo.nome}.csv`; a.click();
  URL.revokeObjectURL(url);
}

/** Balanço do período: receitas (pagamentos do período), despesas lançadas à mão e o resultado, no período inteiro ou por campeonato. */
export default function BalancoDoPeriodoPagina() {
  const { confirmar, pedirTexto } = useDialogo();
  const { id, periodoId } = useParams<{ id: string; periodoId: string }>();
  const navigate = useNavigate();
  const [balanco, setBalanco] = useState<BalancoDoPeriodo | null>(null);
  const [temporadaId, setTemporadaId] = useState('');
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [form, setForm] = useState<Formulario | null>(null);
  const [erroForm, setErroForm] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [arquivos, setArquivos] = useState<File[]>([]);

  const carregar = useCallback(async () => {
    if (!id || !periodoId) return;
    try {
      setBalanco(await obterBalancoDoPeriodo(id, periodoId, temporadaId || null));
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível carregar o balanço.');
    }
  }, [id, periodoId, temporadaId]);

  useEffect(() => { void carregar(); }, [carregar]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  const nova = () => { setErroForm(''); setArquivos([]); setForm({ id: null, data: '', descricao: '', categoria: 'Quadra', valor: '', temporadaId: temporadaId, referencia: '' }); };
  const editar = (d: DespesaDoPeriodo) => {
    setErroForm(''); setArquivos([]);
    setForm({ id: d.id, data: formatarData(d.data), descricao: d.descricao, categoria: d.categoria, valor: String(d.valor).replace('.', ','), temporadaId: d.temporadaId ?? '', referencia: d.referencia ?? '' });
  };

  async function salvar() {
    if (!id || !periodoId || !form) return;
    if (!dataValida(form.data)) { setErroForm('Informe a data da despesa.'); return; }
    if (!form.descricao.trim()) { setErroForm('Informe a descrição.'); return; }
    const valor = paraNumero(form.valor);
    if (!(valor > 0)) { setErroForm('Informe um valor maior que zero.'); return; }
    const dados = { temporadaId: form.temporadaId || null, data: ddmmParaIso(form.data), descricao: form.descricao.trim(), categoria: form.categoria, valor, referencia: form.referencia.trim() || null };
    setSalvando(true); setErroForm('');
    try {
      let despesaId = form.id;
      if (despesaId) await atualizarDespesa(id, periodoId, despesaId, dados); else despesaId = (await criarDespesa(id, periodoId, dados)).id;
      // A despesa já está gravada: se um arquivo falhar, ela fica e o erro diz qual (dá para anexar de novo pela lista).
      const falhas: string[] = [];
      for (const arq of arquivos) {
        try { await enviarComprovanteDeDespesa(id, periodoId, despesaId, arq); }
        catch (e) { falhas.push(`${arq.name}: ${e instanceof Error ? e.message : 'erro ao enviar'}`); }
      }
      setForm(null);
      setAviso(falhas.length ? `Despesa salva, mas ${falhas.join('; ')}` : form.id ? 'Despesa salva.' : 'Despesa lançada.');
      await carregar();
    } catch (e) {
      setErroForm(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  async function anexar(d: DespesaDoPeriodo, lista: FileList | null) {
    if (!id || !periodoId || !lista) return;
    setErro('');
    for (const arq of Array.from(lista)) {
      try { await enviarComprovanteDeDespesa(id, periodoId, d.id, arq); }
      catch (e) { setErro(`${arq.name}: ${e instanceof Error ? e.message : 'não foi possível enviar'}`); break; }
    }
    await carregar();
  }

  async function abrir(d: DespesaDoPeriodo, comprovanteId: string) {
    if (!id || !periodoId) return;
    try { await abrirComprovanteDeDespesa(id, periodoId, d.id, comprovanteId); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível abrir o comprovante.'); }
  }

  async function removerComprovante(d: DespesaDoPeriodo, comprovanteId: string, nome: string) {
    if (!id || !periodoId || !(await confirmar({ titulo: 'Remover comprovante', mensagem: `Remover o comprovante "${nome}"?`, confirmar: 'Remover', perigo: true }))) return;
    try { await excluirComprovanteDeDespesa(id, periodoId, d.id, comprovanteId); await carregar(); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível remover o comprovante.'); }
  }

  async function fechar() {
    if (!id || !periodoId || !(await confirmar({ titulo: 'Fechar as contas', mensagem: 'Fechar as contas deste período? Depois disso ninguém lança, edita nem exclui despesas e comprovantes, até a gestão reabrir.', confirmar: 'Fechar as contas' }))) return;
    try { await fecharContasDoPeriodo(id, periodoId); setAviso('Contas fechadas.'); await carregar(); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível fechar as contas.'); }
  }

  async function reabrir() {
    if (!id || !periodoId) return;
    const motivo = await pedirTexto({ titulo: 'Reabrir as contas', mensagem: 'Por que reabrir as contas? O motivo fica registrado.', rotulo: 'Motivo', confirmar: 'Reabrir' });
    if (motivo === null) return;
    try { await reabrirContasDoPeriodo(id, periodoId, motivo); setAviso('Contas reabertas.'); await carregar(); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível reabrir as contas.'); }
  }

  async function excluir(d: DespesaDoPeriodo) {
    if (!id || !periodoId || !(await confirmar({ titulo: 'Excluir despesa', mensagem: `Excluir a despesa "${d.descricao}" (${formatarMoeda(d.valor)})?`, confirmar: 'Excluir', perigo: true }))) return;
    try {
      await excluirDespesa(id, periodoId, d.id);
      setAviso('Despesa excluída.');
      await carregar();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Não foi possível excluir.');
    }
  }

  if (erro && !balanco) return <div className={base.page}><p className={base.erroGlobal} role="alert">{erro}</p></div>;
  if (!balanco) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;
  const b = balanco;
  const fechadas = b.periodo.contasFechadas;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/periodos`)}>‹ Períodos</button>
      </p>
      <h1 className={base.titulo}>Balanço · {b.periodo.nome}</h1>
      <p className={base.sub}>
        {formatarData(b.periodo.inicio)} a {formatarData(b.periodo.fim)}. Receitas: pagamentos registrados nas temporadas do período, mesmo os feitos antes de ele começar (estornos não contam).
        Despesas: lançadas aqui. Só a gestão vê o balanço. {temporadaId && 'Por campeonato, a anuidade (receita do período) não entra.'}
      </p>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}

      <div className={base.toolbar}>
        <select className={base.input} style={{ maxWidth: 320 }} aria-label="Campeonato" value={temporadaId} onChange={e => setTemporadaId(e.target.value)}>
          <option value="">Período inteiro</option>
          {b.temporadas.map(t => <option key={t.id} value={t.id}>{t.nome}</option>)}
        </select>
        <span style={{ flex: 1 }} />
        <button className={base.btnSecondary} onClick={() => baixarCsv(b)}>Exportar CSV</button>
        {fechadas
          ? <button className={base.btnSecondary} onClick={() => void reabrir()}>Reabrir contas</button>
          : <>
              <button className={base.btnSecondary} onClick={() => void fechar()}>Fechar contas</button>
              <button className={base.btnPrimary} onClick={nova}>+ Lançar despesa</button>
            </>}
      </div>
      {fechadas && (
        <p className={base.info} role="status" data-testid="contas-fechadas">
          Contas fechadas{b.periodo.contasFechadasEm ? ` em ${new Date(b.periodo.contasFechadasEm).toLocaleDateString('pt-BR')}` : ''}. As despesas e os comprovantes não podem ser alterados; as receitas continuam entrando.
        </p>
      )}

      <div className={base.chips}>
        <span className={base.chip}>Receitas <b>{formatarMoeda(b.totalReceitas)}</b></span>
        <span className={base.chip}>Despesas <b>{formatarMoeda(b.totalDespesas)}</b></span>
        <span className={base.chip}>Resultado <b style={{ color: b.resultado < 0 ? 'var(--pill-inactive-text)' : undefined }}>{formatarMoeda(b.resultado)}</b></span>
        <span className={base.chip} data-testid="a-receber" title={`Taxas de inscrição pendentes ${formatarMoeda(b.aReceberDetalhe.taxas)} · anuidades pendentes ${formatarMoeda(b.aReceberDetalhe.anuidades)} · cobrança final ${formatarMoeda(b.aReceberDetalhe.cobrancaFinal)}`}>A receber <b>{formatarMoeda(b.aReceber)}</b></span>
        {b.aDevolver > 0 && <span className={base.chip} data-testid="a-devolver">A devolver (pago a mais) <b>{formatarMoeda(b.aDevolver)}</b></span>}
      </div>
      {b.aReceber > 0 && <p className={base.info} style={{ margin: '4px 0 0' }}>A receber: taxas de inscrição pendentes {formatarMoeda(b.aReceberDetalhe.taxas)}, anuidades pendentes {formatarMoeda(b.aReceberDetalhe.anuidades)} e saldo de cobrança final {formatarMoeda(b.aReceberDetalhe.cobrancaFinal)} ({b.aReceberDetalhe.fichas} inscrição(ões) aguardando a taxa).</p>}

      <h2 className={base.modalTitulo}>Receitas</h2>
      <section className={base.card} style={{ overflowX: 'auto' }}>
        <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
          <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Origem</th><th style={{ textAlign: 'right' }}>Pagamentos</th><th style={{ textAlign: 'right' }}>Valor</th></tr></thead>
          <tbody>
            {b.receitas.map(r => <tr key={r.origem}><td style={cel}>{r.origem}</td><td style={num}>{r.pagamentos}</td><td style={num}>{formatarMoeda(r.valor)}</td></tr>)}
            <tr><td style={cel}><b>Total</b></td><td style={cel} /><td style={num}><b>{formatarMoeda(b.totalReceitas)}</b></td></tr>
          </tbody>
        </table>
      </section>

      <h2 className={base.modalTitulo}>Despesas por categoria</h2>
      <section className={base.card} style={{ overflowX: 'auto' }}>
        <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
          <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Categoria</th><th style={{ textAlign: 'right' }}>Lançamentos</th><th style={{ textAlign: 'right' }}>Valor</th></tr></thead>
          <tbody>
            {b.despesasPorCategoria.map(c => <tr key={c.categoria}><td style={cel}>{ROTULOS_DESPESA[c.categoria]}</td><td style={num}>{c.lancamentos}</td><td style={num}>{formatarMoeda(c.valor)}</td></tr>)}
            <tr><td style={cel}><b>Total</b></td><td style={cel} /><td style={num}><b>{formatarMoeda(b.totalDespesas)}</b></td></tr>
          </tbody>
        </table>
      </section>

      <h2 className={base.modalTitulo}>Lançamentos de despesa</h2>
      {b.despesas.length === 0 ? <div className={base.vazio}>Nenhuma despesa lançada.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead><tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th style={{ padding: '6px 10px' }}>Data</th><th>Descrição</th><th>Categoria</th><th>Campeonato</th><th style={{ textAlign: 'right' }}>Valor</th><th>Comprovantes</th><th /></tr></thead>
            <tbody>
              {b.despesas.map(d => (
                <tr key={d.id}>
                  <td style={cel}>{formatarData(d.data)}</td>
                  <td style={cel}>{d.descricao}{d.referencia && <small> · {d.referencia}</small>}</td>
                  <td style={cel}>{ROTULOS_DESPESA[d.categoria]}</td>
                  <td style={cel}>{d.campeonato ?? '—'}</td>
                  <td style={num}>{formatarMoeda(d.valor)}</td>
                  <td style={cel}>
                    {d.comprovantes.map(c => (
                      <span key={c.id} style={{ display: 'inline-flex', gap: 4, marginRight: 8 }}>
                        <button type="button" className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => void abrir(d, c.id)} title={c.nome}>{c.tipoDoArquivo === 'application/pdf' ? 'PDF' : 'Imagem'}: {c.nome.length > 18 ? `${c.nome.slice(0, 15)}…` : c.nome}</button>
                        {!fechadas && <button type="button" className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} aria-label={`Remover comprovante ${c.nome}`} onClick={() => void removerComprovante(d, c.id, c.nome)}>×</button>}
                      </span>
                    ))}
                    {!fechadas && d.comprovantes.length < 5 && (
                      <label className={`${base.btnSecondary} ${base.btnSm}`} style={{ cursor: 'pointer' }}>
                        + Anexar
                        <input type="file" accept="image/jpeg,image/png,application/pdf" multiple hidden aria-label={`Anexar comprovante a ${d.descricao}`}
                          onChange={e => { void anexar(d, e.target.files); e.target.value = ''; }} />
                      </label>
                    )}
                  </td>
                  <td style={{ ...cel, whiteSpace: 'nowrap' }}>
                    {!fechadas && <>
                      <button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => editar(d)}>Editar</button>{' '}
                      <button className={`${base.btnSecondary} ${base.btnSm} ${base.btnPerigo}`} onClick={() => void excluir(d)}>Excluir</button>
                    </>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}
      {aviso && <div className={base.toast} role="status">{aviso}</div>}

      {form && (
        <div className={base.overlay} onMouseDown={e => { if (e.target === e.currentTarget) setForm(null); }}>
          <div className={base.modal}>
            <h2 className={base.modalTitulo}>{form.id ? 'Editar despesa' : 'Nova despesa'}</h2>
            <div className={base.field}><label htmlFor="dp-data">Data</label><DataInput id="dp-data" value={form.data} onChange={v => setForm({ ...form, data: v })} anoMin={2000} anoMax={2100} /></div>
            <div className={base.field}><label htmlFor="dp-desc">Descrição</label><input id="dp-desc" className={base.input} maxLength={150} value={form.descricao} onChange={e => setForm({ ...form, descricao: e.target.value })} /></div>
            <div className={base.field}>
              <label htmlFor="dp-cat">Categoria</label>
              <select id="dp-cat" className={base.input} value={form.categoria} onChange={e => setForm({ ...form, categoria: e.target.value as CategoriaDeDespesa })}>
                {CATEGORIAS.map(c => <option key={c} value={c}>{ROTULOS_DESPESA[c]}</option>)}
              </select>
            </div>
            <div className={base.field}><label htmlFor="dp-valor">Valor (R$)</label><input id="dp-valor" className={base.input} inputMode="decimal" value={form.valor} onChange={e => setForm({ ...form, valor: e.target.value })} /></div>
            <div className={base.field}>
              <label htmlFor="dp-camp">Campeonato <small>(opcional)</small></label>
              <select id="dp-camp" className={base.input} value={form.temporadaId} onChange={e => setForm({ ...form, temporadaId: e.target.value })}>
                <option value="">— do período, sem campeonato —</option>
                {b.temporadas.map(t => <option key={t.id} value={t.id}>{t.nome}</option>)}
              </select>
            </div>
            <div className={base.field}><label htmlFor="dp-ref">Comprovante <small>(opcional: nº da nota ou recibo)</small></label><input id="dp-ref" className={base.input} maxLength={100} value={form.referencia} onChange={e => setForm({ ...form, referencia: e.target.value })} /></div>
            <div className={base.field}>
              <label htmlFor="dp-arq">Comprovantes <small>(opcional: JPG, PNG ou PDF, até 5 MB cada)</small></label>
              <input id="dp-arq" type="file" multiple accept="image/jpeg,image/png,application/pdf" onChange={e => setArquivos(Array.from(e.target.files ?? []))} />
              {arquivos.length > 0 && <small>{arquivos.length} arquivo(s) para enviar ao salvar</small>}
            </div>
            {erroForm && <p className={base.fieldErro} role="alert">{erroForm}</p>}
            <div className={base.modalFooter}>
              <button className={base.btnSecondary} onClick={() => setForm(null)}>Cancelar</button>
              <button className={base.btnPrimary} onClick={() => void salvar()} disabled={salvando}>{salvando ? 'Salvando...' : 'Salvar'}</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
