'use client';

import { useCallback, useEffect, useState } from 'react';
import { isoParaBr } from '@/lib/inscricao';
import { dataEHora } from '@/lib/detalhe';
import { chamarApi } from '@/lib/sessao';
import PagarOnline from './PagarOnline';

interface Parcela { numero: number; vencimento: string; valor: number; pago: number; situacao: 'Paga' | 'Parcial' | 'AVencer' | 'Atrasada'; diasEmAtraso: number }
interface ComprovanteEnviado { id: string; nome: string; enviadoEm: string | null; valorInformado: number | null; situacao: 'AConferir' | 'Conferido' }
interface Ficha {
  id: string; campeonato: string; ano: number; valorFinal: number | null; pago: number; saldo: number | null;
  parcelas: Parcela[]; comprovantes: ComprovanteEnviado[]; podeEnviar: boolean;
}

const moeda = (v: number | null | undefined) => (v ?? 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
const ROTULO = { Paga: 'Paga', Parcial: 'Parcial', AVencer: 'A vencer', Atrasada: 'Atrasada' } as const;
const CLASSE = { Paga: 'ok', Parcial: '', AVencer: '', Atrasada: 'wo' } as const;
const TIPOS = '.jpg,.jpeg,.png,.pdf,image/jpeg,image/png,application/pdf';

/**
 * Aba "Parcelas" da Minha conta: a cobrança das próprias fichas e o envio do comprovante de um pagamento. O comprovante enviado
 * aqui fica "a conferir": não dá baixa sozinho, quem registra o pagamento é a diretoria.
 */
export default function ParcelasDaConta() {
  const [fichas, setFichas] = useState<Ficha[] | null>(null);
  const [erro, setErro] = useState('');

  const carregar = useCallback(async () => {
    const r = await chamarApi<{ fichas: Ficha[] }>('GET', '/api/participante/parcelas');
    if (!r.ok) { setErro(r.erro); return; }
    setErro('');
    setFichas(r.dados.fichas);
  }, []);

  useEffect(() => { void carregar(); }, [carregar]);

  if (erro && !fichas) return <section className="card"><p className="aviso bad" role="alert">{erro}</p></section>;
  if (!fichas) return <section className="card"><p>Carregando…</p></section>;
  if (fichas.length === 0) {
    return (
      <section className="card" aria-label="Parcelas">
        <h2>Parcelas</h2>
        <p className="muted">Você ainda não tem cobrança. Ela aparece aqui depois que a diretoria gera a cobrança da sua inscrição.</p>
      </section>
    );
  }
  return (
    <>
      {fichas.map(f => <FichaDeCobranca key={f.id} ficha={f} aoEnviar={carregar} />)}
    </>
  );
}

function FichaDeCobranca({ ficha: f, aoEnviar }: { ficha: Ficha; aoEnviar: () => Promise<void> }) {
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [valor, setValor] = useState('');
  const [msg, setMsg] = useState<{ ok: boolean; texto: string } | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar() {
    setMsg(null);
    if (!arquivo) return setMsg({ ok: false, texto: 'Escolha o arquivo do comprovante.' });
    if (arquivo.size > 5 * 1024 * 1024) return setMsg({ ok: false, texto: 'O comprovante deve ter até 5 MB.' });
    const numero = valor.trim() === '' ? null : Number(valor.replace(/\./g, '').replace(',', '.'));
    if (numero !== null && (!Number.isFinite(numero) || numero <= 0)) return setMsg({ ok: false, texto: 'Informe um valor válido ou deixe em branco.' });
    const form = new FormData();
    form.append('arquivo', arquivo);
    if (numero !== null) form.append('valor', String(numero));
    setEnviando(true);
    const r = await chamarApi('POST', `/api/participante/inscricoes/${f.id}/comprovantes`, form);
    setEnviando(false);
    if (!r.ok) return setMsg({ ok: false, texto: r.erro });
    setArquivo(null); setValor('');
    setMsg({ ok: true, texto: 'Comprovante enviado. A diretoria vai conferir e registrar o pagamento; até lá ele aparece como "a conferir".' });
    await aoEnviar();
  }

  return (
    <section className="card" aria-label={`Parcelas de ${f.campeonato} ${f.ano}`}>
      <h2>{f.campeonato} · {f.ano}</h2>
      <p className="muted">
        Total {moeda(f.valorFinal)} · pago {moeda(f.pago)} ·{' '}
        {(f.saldo ?? 0) < 0 ? <b className="pago-a-mais">pago a mais {moeda(-(f.saldo ?? 0))}</b> : <b>saldo {moeda(f.saldo)}</b>}
      </p>

      {f.parcelas.length > 0 ? (
        <div className="tabela-rolavel">
          <table>
            <thead><tr><th>Parcela</th><th>Vencimento</th><th>Valor</th><th>Pago</th><th>Situação</th></tr></thead>
            <tbody>
              {f.parcelas.map(p => (
                <tr key={p.numero}>
                  <td>{p.numero}/{f.parcelas.length}</td>
                  <td>{isoParaBr(p.vencimento)}</td>
                  <td>{moeda(p.valor)}</td>
                  <td>{moeda(p.pago)}</td>
                  <td>
                    <span className={`badge ${CLASSE[p.situacao]}`}>{ROTULO[p.situacao]}</span>
                    {p.situacao === 'Atrasada' && <div className="small muted">{p.diasEmAtraso} {p.diasEmAtraso === 1 ? 'dia' : 'dias'} de atraso</div>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
        <p className="muted">Esta cobrança não está dividida em parcelas.</p>
      )}

      <h3>Comprovantes enviados</h3>
      {f.comprovantes.length === 0 ? (
        <p className="muted">Nenhum comprovante enviado.</p>
      ) : (
        <ul className="lista-simples">
          {f.comprovantes.map(c => (
            <li key={c.id}>
              📎 {c.nome}{c.valorInformado != null && <> · {moeda(c.valorInformado)}</>}{c.enviadoEm && <> · {dataEHora(c.enviadoEm)}</>}{' '}
              <span className={`badge ${c.situacao === 'Conferido' ? 'ok' : 'wo'}`}>{c.situacao === 'Conferido' ? 'Pagamento registrado' : 'A conferir'}</span>
            </li>
          ))}
        </ul>
      )}

      {(f.saldo ?? 0) > 0 && <PagarOnline inscricaoId={f.id} tipo="Saldo" saldo={f.saldo ?? 0} aoMudar={aoEnviar} />}

      {(f.saldo ?? 0) > 0 && (
        f.podeEnviar ? (
          <div className="envio-comprovante">
            <h3>Enviar comprovante de pagamento</h3>
            <p className="small muted">JPG, PNG ou PDF, até 5 MB. Só a diretoria vê. Enviar o comprovante <b>não dá baixa na parcela</b>: a diretoria confere e registra o pagamento.</p>
            <div className="f">
              <label htmlFor={`pc-arq-${f.id}`}>Arquivo</label>
              <input id={`pc-arq-${f.id}`} type="file" accept={TIPOS} onChange={e => { setArquivo(e.target.files?.[0] ?? null); setMsg(null); }} />
            </div>
            <div className="f">
              <label htmlFor={`pc-valor-${f.id}`}>Valor pago em R$ <small>(opcional, ajuda a diretoria)</small></label>
              <input id={`pc-valor-${f.id}`} type="text" inputMode="decimal" value={valor} onChange={e => setValor(e.target.value)} placeholder="Ex.: 100,00" />
            </div>
            {msg && <p className={`aviso ${msg.ok ? 'ok' : 'bad'}`} role="status">{msg.texto}</p>}
            <button className="btn primary" type="button" disabled={enviando} onClick={enviar}>{enviando ? 'Enviando…' : 'Enviar comprovante'}</button>
          </div>
        ) : (
          <p className="aviso info">Você já tem comprovantes esperando conferência. Assim que a diretoria registrar os pagamentos, você poderá enviar outros.</p>
        )
      )}
    </section>
  );
}
