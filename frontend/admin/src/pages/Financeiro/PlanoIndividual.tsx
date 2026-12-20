import { useMemo, useState } from 'react';
import { type Ficha, type PlanoIndividualDaFicha } from '../../api/inscricoes';
import { formatarData, formatarMoeda } from '../../utils/formatacao';
import styles from '../Inscricoes/Inscricoes.module.css';

export interface PlanoDeParcelas { primeiraParcela: string; numeroParcelas: number; diaVencimento: number }

type SituacaoPrevista = 'Paga' | 'Parcial' | 'AVencer' | 'Atrasada';
interface ParcelaPrevista { numero: number; vencimento: Date; valor: number; pago: number; situacao: SituacaoPrevista }

const MESES = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'];
const DIAS = [1, 5, 10, 15, 20, 25, 28];
const MAX_PARCELAS = 24;

const rotuloDoMes = (aaaaMm: string) => { const [a, m] = aaaaMm.split('-').map(Number); return `${MESES[m - 1]}/${a}`; };

/** Mesma conta do servidor (ParcelasDaFicha): (valor final − taxa) ÷ n, a última leva a diferença; o pago do saldo quita em ordem. */
export function parcelasPrevistas(ficha: Ficha, taxa: number, plano: PlanoDeParcelas, hoje: Date): ParcelaPrevista[] {
  const base = Math.max(0, (ficha.financeiro.valorFinal ?? 0) - taxa);
  const n = plano.numeroParcelas;
  if (base <= 0 || n < 1) return [];
  const [ano, mes] = plano.primeiraParcela.split('-').map(Number);
  const vb = Math.floor((base / n) * 100) / 100;
  let resto = ficha.financeiro.pagamentos.filter(p => !p.estornado && p.tipo === 'Saldo').reduce((s, p) => s + p.valor, 0);
  const inicioHoje = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate());
  return Array.from({ length: n }, (_, k) => {
    const valor = k === n - 1 ? Math.round((base - vb * (n - 1)) * 100) / 100 : vb;
    const vencimento = new Date(ano, mes - 1 + k, plano.diaVencimento);
    const pago = Math.min(valor, resto);
    resto -= pago;
    const situacao: SituacaoPrevista = pago >= valor - 0.001 ? 'Paga' : vencimento < inicioHoje ? 'Atrasada' : pago > 0 ? 'Parcial' : 'AVencer';
    return { numero: k + 1, vencimento, valor, pago, situacao };
  });
}

const textoDaSituacao = (s: SituacaoPrevista) => s === 'Paga' ? 'Paga' : s === 'Parcial' ? 'Paga em parte' : s === 'Atrasada' ? 'Já vencida' : 'A vencer';
const dataIso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

function TabelaPrevista({ parcelas }: { parcelas: ParcelaPrevista[] }) {
  return (
    <table className={styles.tabela}>
      <thead><tr><th>#</th><th>Vencimento</th><th className={styles.direita}>Valor</th><th className={styles.direita}>Pago</th><th>Situação</th></tr></thead>
      <tbody>
        {parcelas.map(p => (
          <tr key={p.numero}>
            <td>{p.numero}/{parcelas.length}</td><td>{formatarData(dataIso(p.vencimento))}</td>
            <td className={styles.direita}>{formatarMoeda(p.valor)}</td><td className={styles.direita}>{formatarMoeda(p.pago)}</td>
            <td>{textoDaSituacao(p.situacao)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

const valorEmAtraso = (ps: ParcelaPrevista[]) => ps.filter(p => p.situacao === 'Atrasada').reduce((s, p) => s + p.valor - p.pago, 0);

/** Define ou troca o plano de parcelas só desta ficha, com prévia do cronograma. O motivo é obrigatório e vai para a auditoria. */
export function ModalPlanoIndividual({ ficha, taxa, planoDaTemporada, aoSalvar, aoVoltar }: {
  ficha: Ficha;
  taxa: number;
  planoDaTemporada: PlanoDeParcelas | null;
  aoSalvar: (plano: PlanoDeParcelas & { motivo: string }) => Promise<void>;
  aoVoltar: () => void;
}) {
  const atual: PlanoIndividualDaFicha | null | undefined = ficha.financeiro.planoIndividual;
  const hoje = useMemo(() => new Date(), []);
  const meses = useMemo(() => {
    // Do mês passado até 18 meses à frente (o mês do plano atual entra sempre, mesmo se for mais antigo).
    const lista: string[] = [];
    for (let k = -1; k <= 18; k++) { const d = new Date(hoje.getFullYear(), hoje.getMonth() + k, 1); lista.push(`${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`); }
    const extras = [atual?.primeiraParcela, planoDaTemporada?.primeiraParcela].filter((m): m is string => !!m && !lista.includes(m));
    return [...extras, ...lista].sort();
  }, [hoje, atual, planoDaTemporada]);

  const inicial = atual ?? planoDaTemporada ?? { primeiraParcela: meses[2] ?? meses[0], numeroParcelas: 6, diaVencimento: 10 };
  const [mes, setMes] = useState(inicial.primeiraParcela);
  const [n, setN] = useState(inicial.numeroParcelas);
  const [dia, setDia] = useState(inicial.diaVencimento);
  const [motivo, setMotivo] = useState(atual?.motivo ?? '');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  const previa = useMemo(() => parcelasPrevistas(ficha, taxa, { primeiraParcela: mes, numeroParcelas: n, diaVencimento: dia }, hoje), [ficha, taxa, mes, n, dia, hoje]);
  const vencidas = previa.filter(p => p.situacao === 'Atrasada');
  const motivoOk = motivo.trim().length >= 5;

  async function salvar() {
    setSalvando(true); setErro('');
    try { await aoSalvar({ primeiraParcela: mes, numeroParcelas: n, diaVencimento: dia, motivo: motivo.trim() }); }
    catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível salvar o plano.'); setSalvando(false); }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) aoVoltar(); }}>
      <div className={styles.modal} role="dialog" aria-label="Plano individual de parcelas">
        <h2 className={styles.modalTitulo}>{atual ? 'Alterar' : 'Definir'} plano individual — {ficha.pessoa.nome}</h2>
        <p className={styles.modalTexto}>
          Cobrança final de {formatarMoeda(Math.max(0, (ficha.financeiro.valorFinal ?? 0) - taxa))} (valor final menos a taxa de {formatarMoeda(taxa)}) · já pago do saldo {formatarMoeda(previa.reduce((s, p) => s + p.pago, 0))}.
        </p>
        {erro && <p className={styles.erroGlobal} role="alert">{erro}</p>}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 10 }}>
          <div className={styles.field}>
            <label htmlFor="pi-mes">Mês da 1ª parcela</label>
            <select id="pi-mes" className={styles.select} value={mes} onChange={e => setMes(e.target.value)}>
              {meses.map(m => <option key={m} value={m}>{rotuloDoMes(m)}</option>)}
            </select>
          </div>
          <div className={styles.field}>
            <label htmlFor="pi-n">Nº de parcelas</label>
            <select id="pi-n" className={styles.select} value={n} onChange={e => setN(Number(e.target.value))}>
              {Array.from({ length: MAX_PARCELAS }, (_, k) => k + 1).map(v => <option key={v} value={v}>{v}</option>)}
            </select>
          </div>
          <div className={styles.field}>
            <label htmlFor="pi-dia">Dia do vencimento</label>
            <select id="pi-dia" className={styles.select} value={dia} onChange={e => setDia(Number(e.target.value))}>
              {(DIAS.includes(dia) ? DIAS : [...DIAS, dia].sort((a, b) => a - b)).map(v => <option key={v} value={v}>{v}</option>)}
            </select>
          </div>
        </div>
        <div className={styles.field}>
          <label htmlFor="pi-motivo">Motivo <small>(obrigatório; vai para a auditoria)</small></label>
          <textarea id="pi-motivo" className={styles.textarea} maxLength={300} value={motivo} onChange={e => setMotivo(e.target.value)} />
        </div>
        <b style={{ fontSize: 12 }}>Como ficará o cronograma</b>
        <TabelaPrevista parcelas={previa} />
        {vencidas.length > 0 && (
          <p className={styles.dica} role="status">
            ⚠ Com este plano, {vencidas.length} parcela(s) já nasce(m) vencida(s) ({formatarMoeda(valorEmAtraso(previa))}). Para dar prazo, escolha um mês de início mais à frente.
          </p>
        )}
        <p className={styles.dica}>O que a pessoa já pagou continua valendo: quita as parcelas em ordem, a partir da primeira do plano novo. Nenhum pagamento é apagado nem alterado.</p>
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={aoVoltar} disabled={salvando}>Cancelar</button>
          <button className={styles.btnPrimary} onClick={salvar} disabled={!motivoOk || salvando}>{salvando ? 'Salvando...' : 'Salvar plano individual'}</button>
        </div>
      </div>
    </div>
  );
}

/** Confirma a volta ao plano da temporada, mostrando como as parcelas ficariam. */
export function ModalVoltarAoPlanoDaTemporada({ ficha, taxa, planoDaTemporada, aoConfirmar, aoCancelar }: {
  ficha: Ficha;
  taxa: number;
  planoDaTemporada: PlanoDeParcelas | null;
  aoConfirmar: () => Promise<void>;
  aoCancelar: () => void;
}) {
  const hoje = useMemo(() => new Date(), []);
  const previa = useMemo(() => planoDaTemporada ? parcelasPrevistas(ficha, taxa, planoDaTemporada, hoje) : [], [ficha, taxa, planoDaTemporada, hoje]);
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const atual = ficha.financeiro.planoIndividual;

  async function confirmar() {
    setSalvando(true); setErro('');
    try { await aoConfirmar(); } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível voltar ao plano da temporada.'); setSalvando(false); }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) aoCancelar(); }}>
      <div className={styles.modal} role="dialog" aria-label="Voltar ao plano da temporada">
        <h2 className={styles.modalTitulo}>Voltar ao plano da temporada — {ficha.pessoa.nome}</h2>
        {erro && <p className={styles.erroGlobal} role="alert">{erro}</p>}
        <p className={styles.modalTexto}>
          A ficha deixa o plano individual{atual ? ` (${atual.numeroParcelas}x, dia ${atual.diaVencimento})` : ''}
          {planoDaTemporada ? ` e passa a seguir o da temporada (${planoDaTemporada.numeroParcelas}x, dia ${planoDaTemporada.diaVencimento}).` : '. A temporada não tem plano de parcelas, então a ficha fica sem cronograma.'}
          {' '}O que já foi pago continua valendo.
        </p>
        {previa.length > 0 && (
          <>
            <TabelaPrevista parcelas={previa} />
            {previa.some(p => p.situacao === 'Atrasada') && <p className={styles.dica} role="status">⚠ Algumas parcelas podem ficar vencidas com o plano da temporada.</p>}
          </>
        )}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={aoCancelar} disabled={salvando}>Cancelar</button>
          <button className={styles.btnPrimary} onClick={confirmar} disabled={salvando}>{salvando ? 'Salvando...' : 'Voltar ao plano da temporada'}</button>
        </div>
      </div>
    </div>
  );
}
