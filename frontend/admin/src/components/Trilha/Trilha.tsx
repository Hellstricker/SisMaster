import { Link } from 'react-router-dom';
import styles from './Trilha.module.css';

export interface PassoDaTrilha { rotulo: string; para?: string }

/** "Campeonato Baiano Master › 2027 › Inscrições": onde a pessoa está e como subir de nível. O último passo (sem link) é a página atual. */
export default function Trilha({ passos }: { passos: PassoDaTrilha[] }) {
  return (
    <nav aria-label="Você está em" className={styles.trilha}>
      <ol>
        {passos.map((p, i) => (
          <li key={i}>
            {p.para ? <Link to={p.para}>{p.rotulo}</Link> : <span aria-current="page">{p.rotulo}</span>}
          </li>
        ))}
      </ol>
    </nav>
  );
}
