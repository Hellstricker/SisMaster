import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ROTULO_SITUACAO, type SituacaoDaCobranca, type VisaoGeral, obterVisaoGeral } from '../../api/cobranca';
import { formatarMoeda } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

const cel: React.CSSProperties = { padding: '8px 10px', borderTop: '1px solid var(--border)' };
const num: React.CSSProperties = { ...cel, textAlign: 'right', fontVariantNumeric: 'tabular-nums' };
const ESTILO: Record<SituacaoDaCobranca, string> = { SemCobranca: base.stPlanejada, Cobrada: base.stEmAndamento, PagaParcialmente: base.stEmAndamento, Paga: base.stEncerrada };

/** Primeira tela da cobrança do sistema (só o Administrador): o que foi cobrado, pago e está em aberto, por período. */
export default function VisaoGeralDaCobranca() {
  const navigate = useNavigate();
  const [dados, setDados] = useState<VisaoGeral | null>(null);
  const [erro, setErro] = useState('');

  useEffect(() => {
    obterVisaoGeral().then(setDados).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, []);

  if (erro) return <div className={base.page}><p className={base.erroGlobal} role="alert">{erro}</p></div>;
  if (!dados) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;

  return (
    <div className={base.page}>
      <h1 className={base.titulo}>Cobrança do sistema</h1>
      <p className={base.sub}>
        O uso do sistema é cobrado por associado em cada período, com o valor calculado a partir dos custos do sistema mais uma margem. Só o Administrador vê esta área.
      </p>
      <p style={{ margin: '0 0 8px' }}>
        <button className={base.btnSecondary} onClick={() => navigate('/cobranca-sistema/custos')}>Custos do sistema</button>
      </p>
      <div className={base.chips}>
        <span className={base.chip} data-testid="total-cobrado">Cobrado no total <b>{formatarMoeda(dados.totalCobrado)}</b></span>
        <span className={base.chip}>Pago <b>{formatarMoeda(dados.totalPago)}</b></span>
        <span className={base.chip} data-testid="em-aberto">Em aberto <b>{formatarMoeda(dados.emAberto)}</b></span>
      </div>
      {dados.periodos.length === 0 ? <div className={base.vazio}>Nenhum período cadastrado.</div> : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
                <th style={{ padding: '6px 10px' }}>Período</th><th>Associação</th>
                <th style={{ textAlign: 'right' }}>Associados</th><th style={{ textAlign: 'right' }}>Valor base</th><th style={{ textAlign: 'right' }}>Cobrado/associado</th>
                <th style={{ textAlign: 'right' }}>Cobrado</th><th style={{ textAlign: 'right' }}>Pago</th><th style={{ textAlign: 'right' }}>Saldo</th><th>Situação</th><th />
              </tr>
            </thead>
            <tbody>
              {dados.periodos.map(p => (
                <tr key={p.periodoId} data-testid={`linha-${p.periodoId}`}>
                  <td style={cel}>{p.periodo}</td>
                  <td style={cel}>{p.associacao}</td>
                  <td style={num}>{p.associados}</td>
                  <td style={num}>{p.valorBase == null ? '—' : formatarMoeda(p.valorBase)}</td>
                  <td style={num}>{p.valorCobrado == null ? '—' : formatarMoeda(p.valorCobrado)}</td>
                  <td style={num}>{formatarMoeda(p.cobrado)}</td>
                  <td style={num}>{formatarMoeda(p.pago)}</td>
                  <td style={num}>{formatarMoeda(p.saldo)}</td>
                  <td style={cel}><span className={`${base.status} ${ESTILO[p.situacao]}`}>{ROTULO_SITUACAO[p.situacao]}</span></td>
                  <td style={cel}><button className={`${base.btnSecondary} ${base.btnSm}`} onClick={() => navigate(`/cobranca-sistema/periodos/${p.periodoId}`)}>Abrir</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}
    </div>
  );
}
