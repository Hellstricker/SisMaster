import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { type QuadroDoPeriodo, obterQuadroDoPeriodo } from '../../api/periodos';
import { formatarData, formatarMoeda, aplicarMascaraCpf } from '../../utils/formatacao';
import base from '../Fases/Fases.module.css';

/** Quadro associativo do período: quem é associado nele (cada pessoa uma vez), desde quando e por onde se associou. */
export default function AssociadosDoPeriodo() {
  const { id, periodoId } = useParams<{ id: string; periodoId: string }>();
  const navigate = useNavigate();
  const [quadro, setQuadro] = useState<QuadroDoPeriodo | null>(null);
  const [erro, setErro] = useState('');
  const [busca, setBusca] = useState('');

  useEffect(() => {
    if (!id || !periodoId) return;
    obterQuadroDoPeriodo(id, periodoId).then(setQuadro).catch(e => setErro(e instanceof Error ? e.message : 'Não foi possível carregar.'));
  }, [id, periodoId]);

  const linhas = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    const digitos = busca.replace(/\D/g, '');
    return (quadro?.associados ?? []).filter(a => termo === '' || a.nome.toLowerCase().includes(termo) || (digitos !== '' && a.cpf.includes(digitos)));
  }, [quadro, busca]);

  if (erro) return <div className={base.page}><p className={base.erroGlobal} role="alert">{erro}</p></div>;
  if (!quadro) return <div className={base.page}><p className={base.info}>Carregando...</p></div>;
  const p = quadro.periodo;

  return (
    <div className={base.page}>
      <p className={base.info} style={{ margin: '0 0 6px' }}>
        <button className={base.btnSecondary} onClick={() => navigate(`/associacoes/${id}/periodos`)}>‹ Períodos</button>
      </p>
      <h1 className={base.titulo}>Associados · {p.nome}</h1>
      <p className={base.sub}>
        {formatarData(p.inicio)} a {formatarData(p.fim)} · anuidade {p.anuidade == null ? 'não definida' : formatarMoeda(p.anuidade)}.
        Quem participa de um campeonato de associados fica associado no período inteiro, e cada pessoa aparece uma vez, por mais campeonatos que dispute.
      </p>
      <div className={base.toolbar}>
        <input className={base.input} style={{ maxWidth: 320 }} placeholder="Buscar por nome ou CPF" value={busca} onChange={e => setBusca(e.target.value)} aria-label="Buscar associado" />
        <span className={base.chip}><b>{quadro.associados.length}</b> associado{quadro.associados.length === 1 ? '' : 's'}</span>
      </div>
      {linhas.length === 0 ? (
        <div className={base.vazio}>{quadro.associados.length === 0 ? 'Ninguém se associou neste período ainda.' : 'Nenhum associado encontrado.'}</div>
      ) : (
        <section className={base.card} style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
            <thead>
              <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}>
                <th>Nome</th><th>CPF</th><th>Situação</th><th>Associado desde</th><th>Primeiro período</th><th>Campeonatos</th><th style={{ textAlign: 'right' }}>Pago</th>
              </tr>
            </thead>
            <tbody>
              {linhas.map(a => (
                <tr key={a.pessoaId} style={{ borderTop: '1px solid var(--border)' }}>
                  <td><b>{a.nome}</b></td>
                  <td>{aplicarMascaraCpf(a.cpf)}</td>
                  <td>{a.renovou ? 'Renovou' : 'Novo'}</td>
                  <td>{a.desde ? formatarData(a.desde) : '—'}</td>
                  <td>{a.primeiroPeriodo}</td>
                  <td>{a.origem}</td>
                  <td style={{ textAlign: 'right' }}>{formatarMoeda(a.pago)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      )}

      {quadro.aRenovar && quadro.aRenovar.pessoas.length > 0 && (
        <>
          <h2 className={base.titulo} style={{ fontSize: 18, marginTop: 24 }}>A renovar</h2>
          <p className={base.sub}>
            Eram associados em {quadro.aRenovar.periodoAnterior} e ainda não estão neste período. A pessoa se associa ao participar de um campeonato de associados do período.
          </p>
          <section className={base.card} style={{ overflowX: 'auto' }} data-testid="a-renovar">
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 13 }}>
              <thead>
                <tr style={{ textAlign: 'left', color: 'var(--text-secondary)' }}><th>Nome</th><th>CPF</th><th>E-mail</th><th>Telefone</th></tr>
              </thead>
              <tbody>
                {quadro.aRenovar.pessoas.map(a => (
                  <tr key={a.pessoaId} style={{ borderTop: '1px solid var(--border)' }}>
                    <td><b>{a.nome}</b></td><td>{aplicarMascaraCpf(a.cpf)}</td><td>{a.email ?? '—'}</td><td>{a.telefone ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        </>
      )}
    </div>
  );
}
