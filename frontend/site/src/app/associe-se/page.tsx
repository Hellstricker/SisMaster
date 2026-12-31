import type { Metadata } from 'next';
import Associese from '@/components/inscricao/Associese';

export const metadata: Metadata = { title: 'Associe-se' };

export default function Pagina() {
  return <main className="wrap"><Associese /></main>;
}
