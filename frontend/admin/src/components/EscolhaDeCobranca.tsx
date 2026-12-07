import styles from './EscolhaDeCobranca.module.css';

interface Props {
  /** Quantas fichas ainda não têm cobrança (entraram depois da geração). */
  semCobranca: number;
  onEscolher: (apenasSemCobranca: boolean) => void;
  onCancelar: () => void;
}

/** Com cobranças já geradas, pergunta se recalcula só as fichas novas ou todas, explicando a diferença. */
export default function EscolhaDeCobranca({ semCobranca, onEscolher, onCancelar }: Props) {
  return (
    <div className={styles.overlay} onClick={e => { if (e.target === e.currentTarget) onCancelar(); }}>
      <div className={styles.modal} role="dialog" aria-modal="true" aria-label="Gerar cobranças">
        <h2 className={styles.titulo}>Gerar cobranças</h2>
        <p className={styles.intro}>
          As cobranças desta temporada já foram geradas. {semCobranca === 0
            ? 'Todas as fichas atuais já têm cobrança.'
            : `${semCobranca} ${semCobranca === 1 ? 'ficha entrou' : 'fichas entraram'} depois e ainda não ${semCobranca === 1 ? 'tem' : 'têm'} cobrança.`} Escolha o que recalcular:
        </p>
        <button type="button" className={`${styles.opcao} ${styles.recomendada}`} disabled={semCobranca === 0} onClick={() => onEscolher(true)}>
          <b>Só as fichas sem cobrança</b>
          <span>Calcula apenas as fichas novas. As que já foram cobradas ficam exatamente como estão (valor, desconto e data da cobrança), mesmo que um valor de categoria ou desconto tenha sido alterado depois. Pagamentos não são afetados.</span>
        </button>
        <button type="button" className={styles.opcao} onClick={() => onEscolher(false)}>
          <b>Todas as fichas</b>
          <span>Refaz a conta de todas, com os valores de categoria e descontos de hoje, e regrava a data da cobrança. Use só se você corrigiu algum valor ou desconto e quer que isso valha para quem já foi cobrado; o saldo de quem já pagou pode mudar.</span>
        </button>
        <div className={styles.rodape}><button type="button" className={styles.cancelar} onClick={onCancelar}>Cancelar</button></div>
      </div>
    </div>
  );
}
