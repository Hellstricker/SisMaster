import { useEffect, useState } from 'react';
import { type Ficha, type PreviaDaCobrancaDaFicha, gerarCobrancaDaFicha, obterPreviaDaCobranca } from '../../api/inscricoes';
import { formatarMoeda } from '../../utils/formatacao';
import styles from '../Inscricoes/Inscricoes.module.css';

/** Gerar a cobrança de uma ficha sem cobrança, ou recalcular a de uma ficha já cobrada, mostrando a conta antes de gravar. */
export default function ModalCobrancaDaFicha({ ficha, aoConcluir, aoFechar }: {
  ficha: Ficha;
  aoConcluir: (texto: string) => Promise<void>;
  aoFechar: () => void;
}) {
  const [previa, setPrevia] = useState<PreviaDaCobrancaDaFicha | null>(null);
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  useEffect(() => {
    obterPreviaDaCobranca(ficha.id).then(setPrevia).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível calcular a cobrança.'));
  }, [ficha.id]);

  const recalculo = previa?.jaTemCobranca ?? ficha.financeiro.cobrancaGerada;
  const nova = previa?.nova;
  const atual = previa?.atual;
  const descontoNovo = nova ? nova.porCombinacao + nova.porIndicacao + nova.individual : 0;
  const categorias = ficha.categorias.filter(c => c.status !== 'Recusada').map(c => c.nome).join(' · ');

  async function confirmar() {
    setSalvando(true); setErro('');
    try {
      await gerarCobrancaDaFicha(ficha.id);
      await aoConcluir(recalculo ? 'Cobrança da ficha recalculada.' : 'Cobrança da ficha gerada.');
    } catch (e) { setErro(e instanceof Error ? e.message : 'Não foi possível gravar a cobrança.'); setSalvando(false); }
  }

  return (
    <div className={styles.overlay} onMouseDown={e => { if (e.target === e.currentTarget) aoFechar(); }}>
      <div className={styles.modal} role="dialog" aria-label={recalculo ? 'Recalcular a cobrança da ficha' : 'Gerar a cobrança da ficha'}>
        <h2 className={styles.modalTitulo}>{recalculo ? 'Recalcular a cobrança' : 'Gerar cobrança'} — {ficha.pessoa.nome}</h2>
        <p className={styles.modalTexto}>{categorias}{recalculo ? ` · já pago ${formatarMoeda(ficha.financeiro.totalPago)}` : ''}</p>
        {erro && <p className={styles.erroGlobal} role="alert">{erro}</p>}
        {!previa && !erro && <p className={styles.info}>Calculando...</p>}
        {previa && nova && !recalculo && (
          <table className={styles.tabela}><tbody>
            <tr><td>Total das categorias</td><td className={styles.direita}>{formatarMoeda(nova.total)}</td></tr>
            <tr><td>Desconto por combinação de categorias</td><td className={styles.direita}>− {formatarMoeda(nova.porCombinacao)}</td></tr>
            <tr><td>Desconto por indicação</td><td className={styles.direita}>− {formatarMoeda(nova.porIndicacao)}</td></tr>
            <tr><td>Descontos individuais</td><td className={styles.direita}>− {formatarMoeda(nova.individual)}</td></tr>
            <tr><td><b>Valor final</b></td><td className={styles.direita}><b>{formatarMoeda(nova.final)}</b></td></tr>
            <tr><td>Já pago (taxa de inscrição)</td><td className={styles.direita}>{formatarMoeda(previa.pago)}</td></tr>
            <tr><td><b>Saldo a pagar</b></td><td className={styles.direita}><b>{formatarMoeda(nova.final - previa.pago)}</b></td></tr>
          </tbody></table>
        )}
        {previa && nova && atual && recalculo && (
          <table className={styles.tabela}>
            <thead><tr><th></th><th className={styles.direita}>Cobrança atual</th><th className={styles.direita}>Recalculada hoje</th></tr></thead>
            <tbody>
              <tr><td>Total das categorias</td><td className={styles.direita}>{formatarMoeda(atual.total)}</td><td className={styles.direita}>{formatarMoeda(nova.total)}</td></tr>
              <tr><td>Descontos</td><td className={styles.direita}>− {formatarMoeda(atual.desconto)}</td><td className={styles.direita}>− {formatarMoeda(descontoNovo)}</td></tr>
              <tr><td><b>Valor final</b></td><td className={styles.direita}>{formatarMoeda(atual.final)}</td><td className={styles.direita}><b>{formatarMoeda(nova.final)}</b></td></tr>
              <tr><td><b>Saldo (final − pago)</b></td><td className={styles.direita}>{formatarMoeda(atual.saldo)}</td><td className={styles.direita}><b>{formatarMoeda(nova.final - previa.pago)}</b></td></tr>
            </tbody>
          </table>
        )}
        {previa?.motivo && <p className={styles.erroGlobal} role="status">{previa.motivo}</p>}
        {previa && !previa.motivo && recalculo && (
          <p className={styles.dica}>O valor final e o saldo desta ficha vão mudar. Os pagamentos não são alterados e as parcelas são recalculadas sobre o novo valor.</p>
        )}
        {previa && !previa.motivo && !recalculo && (
          <p className={styles.dica}>A conta usa os valores das categorias e os descontos de hoje. Só esta ficha é cobrada; as demais não mudam.</p>
        )}
        <div className={styles.modalFooter}>
          <button className={styles.btnSecondary} onClick={aoFechar} disabled={salvando}>Cancelar</button>
          <button className={styles.btnPrimary} onClick={confirmar} disabled={!previa || !!previa.motivo || salvando}>
            {salvando ? 'Salvando...' : recalculo ? 'Recalcular cobrança' : 'Gerar cobrança'}
          </button>
        </div>
      </div>
    </div>
  );
}
