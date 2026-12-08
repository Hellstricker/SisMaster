import { useState } from 'react';
import type { Ficha, InclusaoEmCategoria } from '../../api/inscricoes';
import type { TemporadaCategoria } from '../../api/temporadas';
import Modal from './Modal';
import styles from './Inscricoes.module.css';

const POSICOES = ['Armador', 'Ala-armador', 'Ala', 'Ala-pivô', 'Pivô'];

/** Associado (ficha só de associação) que passa a participar do campeonato. Ato só da diretoria. */
export default function ModalIncluirEmCategoria({ ficha, categorias, onConfirmar, onFechar }: {
  ficha: Ficha;
  categorias: TemporadaCategoria[];
  onConfirmar: (dados: InclusaoEmCategoria) => Promise<void>;
  onFechar: () => void;
}) {
  const [f, setF] = useState({
    categoria: '',
    alturaCm: ficha.dados.alturaCm?.toString() ?? '',
    pesoKg: ficha.dados.pesoKg?.toString() ?? '',
    posicao: ficha.dados.posicao ?? '',
    plano: ficha.dados.possuiPlanoSaude,
    nomePlano: ficha.dados.nomePlanoSaude ?? '',
  });
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);
  const campo = <K extends keyof typeof f>(k: K, v: (typeof f)[K]) => { setF(p => ({ ...p, [k]: v })); setErro(''); };

  const escolhida = categorias.find(c => c.id === f.categoria);
  const avisos: string[] = [];
  if (escolhida) {
    if (!escolhida.aceitaAbaixoIdadeMinima && ficha.pessoa.idade < escolhida.idadeMinima) avisos.push(`${ficha.pessoa.idade} anos (mínimo ${escolhida.idadeMinima})`);
    if (escolhida.sexo && escolhida.sexo !== ficha.pessoa.sexo) avisos.push(`categoria ${escolhida.sexo.toLowerCase()}`);
  }

  async function confirmar() {
    if (!f.categoria) { setErro('Escolha a categoria.'); return; }
    if (f.plano && !f.nomePlano.trim()) { setErro('Informe o nome do plano de saúde.'); return; }
    setSalvando(true);
    try {
      await onConfirmar({
        temporadaCategoriaId: f.categoria,
        alturaCm: f.alturaCm ? Number(f.alturaCm) : undefined,
        pesoKg: f.pesoKg ? Number(f.pesoKg) : undefined,
        posicao: f.posicao || undefined,
        possuiPlanoSaude: f.plano,
        nomePlanoSaude: f.plano ? f.nomePlano.trim() : undefined,
      });
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao incluir na categoria.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Modal titulo="Incluir em categoria" erro={erro} salvando={salvando} rotuloConfirmar="Incluir" onConfirmar={confirmar} onFechar={onFechar}>
      <p className={styles.modalTexto}>
        <b>{ficha.pessoa.nome}</b> passa a participar do campeonato. A ficha ganha a categoria como pedido <b>Pendente</b>: aprove-o depois, como os demais.
        {ficha.financeiro.taxaPaga && <> A taxa já paga é aproveitada: ao aprovar, o pedido já fica efetivado.</>}
      </p>
      <div className={styles.field}>
        <label htmlFor="ic-cat">Categoria</label>
        <select id="ic-cat" className={styles.select} value={f.categoria} onChange={e => campo('categoria', e.target.value)}>
          <option value="">Escolha…</option>
          {categorias.map(c => <option key={c.id} value={c.id}>{c.nome}</option>)}
        </select>
        {avisos.length > 0 && <div className={styles.aviso}>Fora do esperado: {avisos.join('; ')}. A justificativa é pedida na aprovação.</div>}
      </div>
      <div className={styles.grid}>
        <div className={styles.field}>
          <label htmlFor="ic-alt">Altura (cm)</label>
          <input id="ic-alt" className={styles.input} inputMode="numeric" value={f.alturaCm} onChange={e => campo('alturaCm', e.target.value.replace(/\D/g, '').slice(0, 3))} />
        </div>
        <div className={styles.field}>
          <label htmlFor="ic-peso">Peso (kg)</label>
          <input id="ic-peso" className={styles.input} inputMode="numeric" value={f.pesoKg} onChange={e => campo('pesoKg', e.target.value.replace(/\D/g, '').slice(0, 3))} />
        </div>
        <div className={styles.field}>
          <label htmlFor="ic-pos">Posição</label>
          <select id="ic-pos" className={styles.select} value={f.posicao} onChange={e => campo('posicao', e.target.value)}>
            <option value="">—</option>
            {POSICOES.map(p => <option key={p} value={p}>{p}</option>)}
          </select>
        </div>
        <div className={styles.field}>
          <label className={styles.check} htmlFor="ic-plano" style={{ marginTop: 22 }}>
            <input id="ic-plano" type="checkbox" checked={f.plano} onChange={e => campo('plano', e.target.checked)} />
            Possui plano de saúde
          </label>
        </div>
        {f.plano && (
          <div className={`${styles.field} ${styles.cheio}`}>
            <label htmlFor="ic-nplano">Nome do plano</label>
            <input id="ic-nplano" className={styles.input} value={f.nomePlano} onChange={e => campo('nomePlano', e.target.value)} />
          </div>
        )}
      </div>
    </Modal>
  );
}
