import { useEffect, useState } from 'react';
import { obterAoVivoNoSite, salvarAoVivoNoSite } from '../../api/associacoes';
import base from '../Fases/Fases.module.css';

/**
 * Liga ou desliga a exibição do jogo ao vivo no site desta associação. Desligado, o jogo em andamento aparece como agendado,
 * sem placar, relógio nem o bloco "Ao vivo agora" da tela inicial. Grava na hora (não depende do "Salvar e publicar").
 */
export default function AoVivoNoSite({ associacaoId }: { associacaoId: string }) {
  const [ligado, setLigado] = useState<boolean | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');

  useEffect(() => {
    obterAoVivoNoSite(associacaoId).then(c => setLigado(c.habilitado)).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, [associacaoId]);
  useEffect(() => {
    if (!aviso) return;
    const t = setTimeout(() => setAviso(''), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  async function mudar(valor: boolean) {
    const anterior = ligado;
    setLigado(valor); // a caixa muda na hora; se o servidor recusar, volta
    setSalvando(true);
    setErro('');
    try {
      await salvarAoVivoNoSite(associacaoId, valor);
      setAviso(valor ? 'Jogo ao vivo ligado no site.' : 'Jogo ao vivo desligado no site.');
    } catch (e) {
      setLigado(anterior);
      setErro(e instanceof Error ? e.message : 'Não foi possível salvar.');
    } finally {
      setSalvando(false);
    }
  }

  if (ligado === null) return erro ? <p className={base.erroGlobal} role="alert">{erro}</p> : null;

  return (
    <section className={base.card} style={{ marginBottom: 16 }} data-testid="ao-vivo-no-site">
      <h2 className={base.titulo} style={{ fontSize: 18 }}>Jogo ao vivo no site</h2>
      {erro && <p className={base.erroGlobal} role="alert">{erro}</p>}
      <label style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
        <input type="checkbox" checked={ligado} disabled={salvando} onChange={e => mudar(e.target.checked)} />
        <strong>Mostrar o jogo ao vivo no site</strong>
      </label>
      <p className={base.sub} style={{ marginBottom: 0 }}>
        Ligado: a tela inicial mostra o bloco "Ao vivo agora" com placar e relógio, e a página do jogo acompanha a súmula em tempo real.
        Desligado: o jogo em andamento aparece como agendado, sem placar nem súmula parcial, até ser encerrado. Esta opção grava na hora.
      </p>
      {aviso && <div className={base.toast} role="status">{aviso}</div>}
    </section>
  );
}
