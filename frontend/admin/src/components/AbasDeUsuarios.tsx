import { Link } from 'react-router-dom';
import styles from '../pages/Associacoes/ListaAssociacoes.module.css';

/** Abas "Equipe" e "Contas do site" da área de Usuários (só o Administrador vê a segunda). */
export default function AbasDeUsuarios({ ativa }: { ativa: 'equipe' | 'site' }) {
  return (
    <div className={styles.searchRow} role="tablist" aria-label="Tipo de usuário">
      <Link role="tab" aria-selected={ativa === 'equipe'} className={ativa === 'equipe' ? styles.btnPrimary : styles.btnToggle} to="/usuarios">Equipe</Link>
      <Link role="tab" aria-selected={ativa === 'site'} className={ativa === 'site' ? styles.btnPrimary : styles.btnToggle} to="/usuarios/contas-do-site">Contas do site</Link>
    </div>
  );
}
