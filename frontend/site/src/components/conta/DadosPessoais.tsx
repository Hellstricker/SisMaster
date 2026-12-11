'use client';

import { useCallback, useEffect, useState } from 'react';
import Link from 'next/link';
import { dataParaIso, isoParaBr, mascaraCep, mascaraData, mascaraTelefone } from '@/lib/inscricao';
import { chamarApi } from '@/lib/sessao';

const TIPOS_SANGUINEOS: [string, string][] = [
  ['', 'Prefiro não informar'], ['A+', 'A+'], ['A-', 'A−'], ['B+', 'B+'], ['B-', 'B−'], ['AB+', 'AB+'], ['AB-', 'AB−'], ['O+', 'O+'], ['O-', 'O−'], ['NaoSei', 'Não sei'],
];
const UFS = ['AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO'];

export interface PessoaDaConta {
  nome: string; cpfMascarado: string; nascimento: string; sexo: string; telefone: string | null; telefoneWhatsapp?: boolean; email: string; apelido?: string | null;
  complementares?: {
    rg: string | null; instagram: string | null; cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null; bairro: string | null;
    cidade: string | null; uf: string | null; tipoSanguineo: string | null; contatoEmergenciaNome: string | null; contatoEmergenciaTelefone: string | null;
  };
}

interface Pedido { id: string; campo: 'Nome' | 'Nascimento' | 'Sexo'; valorAtual: string; valorNovo: string; motivo: string; criadoEm: string | null; situacao: 'EmAnalise' | 'Aprovado' | 'Recusado'; motivoDaDecisao: string | null }

const ROTULO_CAMPO = { Nome: 'Nome', Nascimento: 'Nascimento', Sexo: 'Sexo' } as const;
const ROTULO_SITUACAO = { EmAnalise: 'Em análise', Aprovado: 'Aprovado', Recusado: 'Recusado' } as const;
const CLASSE_SITUACAO = { EmAnalise: 'st-Pendente', Aprovado: 'st-Efetivada', Recusado: 'st-Recusada' } as const;

const texto = (v: string | null | undefined) => v ?? '';
const valorLegivel = (campo: Pedido['campo'], v: string) => (campo === 'Nascimento' ? isoParaBr(v) : v);

/**
 * Dados pessoais da conta. Contato, apelido, endereço, emergência e saúde mudam na hora. Nome, nascimento e sexo viram pedido de correção que a
 * diretoria decide. O CPF não muda aqui. O e-mail muda em dois passos (link no e-mail novo, aviso no antigo).
 */
export default function DadosPessoais({ pessoa, aoSalvar }: { pessoa: PessoaDaConta; aoSalvar: () => void }) {
  const c = pessoa.complementares;
  const [telefone, setTelefone] = useState(pessoa.telefone ? mascaraTelefone(pessoa.telefone) : '');
  const [whats, setWhats] = useState(pessoa.telefoneWhatsapp ?? false);
  const [apelido, setApelido] = useState(texto(pessoa.apelido));
  const [rg, setRg] = useState(texto(c?.rg));
  const [instagram, setInstagram] = useState(texto(c?.instagram));
  const [cep, setCep] = useState(c?.cep ? mascaraCep(c.cep) : '');
  const [logradouro, setLogradouro] = useState(texto(c?.logradouro));
  const [numero, setNumero] = useState(texto(c?.numero));
  const [complemento, setComplemento] = useState(texto(c?.complemento));
  const [bairro, setBairro] = useState(texto(c?.bairro));
  const [cidade, setCidade] = useState(texto(c?.cidade));
  const [uf, setUf] = useState(texto(c?.uf));
  const [sangue, setSangue] = useState(texto(c?.tipoSanguineo));
  const [emergNome, setEmergNome] = useState(texto(c?.contatoEmergenciaNome));
  const [emergTel, setEmergTel] = useState(c?.contatoEmergenciaTelefone ? mascaraTelefone(c.contatoEmergenciaTelefone) : '');
  const [cepMsg, setCepMsg] = useState('');
  const [msg, setMsg] = useState<{ ok: boolean; texto: string } | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const [pedidos, setPedidos] = useState<Pedido[]>([]);
  const [pedindo, setPedindo] = useState(false);
  const [campo, setCampo] = useState<Pedido['campo']>('Nascimento');
  const [valorNovo, setValorNovo] = useState('');
  const [motivo, setMotivo] = useState('');
  const [msgPedido, setMsgPedido] = useState<{ ok: boolean; texto: string } | null>(null);

  const [trocandoEmail, setTrocandoEmail] = useState(false);
  const [novoEmail, setNovoEmail] = useState('');
  const [senhaAtual, setSenhaAtual] = useState('');
  const [msgEmail, setMsgEmail] = useState<{ ok: boolean; texto: string } | null>(null);

  const carregarPedidos = useCallback(async () => {
    const r = await chamarApi<Pedido[]>('GET', '/api/participante/pedidos-de-correcao');
    if (r.ok) setPedidos(r.dados);
  }, []);
  useEffect(() => { void carregarPedidos(); }, [carregarPedidos]);

  /** Com o CEP completo, busca o endereço e preenche só o que ainda está vazio. */
  async function mudarCep(textoDigitado: string) {
    const mascarado = mascaraCep(textoDigitado);
    setCep(mascarado);
    setCepMsg('');
    const digitos = mascarado.replace(/\D/g, '');
    if (digitos.length !== 8) return;
    setCepMsg('Buscando o endereço…');
    const r = await chamarApi<{ logradouro?: string; bairro?: string; cidade?: string; uf?: string }>('GET', `/api/cep/${digitos}`);
    if (!r.ok || !r.dados) { setCepMsg('CEP não encontrado: preencha o endereço à mão.'); return; }
    const e = r.dados;
    setLogradouro(v => v || e.logradouro || ''); setBairro(v => v || e.bairro || ''); setCidade(v => v || e.cidade || ''); setUf(v => v || e.uf || '');
    setCepMsg('Endereço preenchido pelo CEP: confira e complete o número.');
  }

  async function salvar() {
    setMsg(null);
    const digitos = telefone.replace(/\D/g, '');
    if (digitos && digitos.length < 10) return setMsg({ ok: false, texto: 'Informe o telefone com DDD.' });
    const digitosEmerg = emergTel.replace(/\D/g, '');
    if (digitosEmerg && ![10, 11].includes(digitosEmerg.length)) return setMsg({ ok: false, texto: 'Telefone de emergência incompleto: informe o DDD e o número.' });
    const nulo = (v: string) => v.trim() || null;
    setOcupado(true);
    const r = await chamarApi('PUT', '/api/participante/meus-dados', {
      telefone: digitos || null, telefoneWhatsapp: !!digitos && whats, apelido: apelido.trim(),
      complementares: {
        rg: nulo(rg), instagram: nulo(instagram), cep: cep.replace(/\D/g, '') || null, logradouro: nulo(logradouro), numero: nulo(numero), complemento: nulo(complemento),
        bairro: nulo(bairro), cidade: nulo(cidade), uf: nulo(uf), tipoSanguineo: nulo(sangue), contatoEmergenciaNome: nulo(emergNome), contatoEmergenciaTelefone: digitosEmerg || null,
      },
    });
    setOcupado(false);
    if (!r.ok) return setMsg({ ok: false, texto: r.erro });
    setMsg({ ok: true, texto: 'Dados atualizados.' });
    aoSalvar();
  }

  async function pedirCorrecao() {
    setMsgPedido(null);
    let valor = valorNovo.trim();
    if (campo === 'Nascimento') {
      const iso = dataParaIso(valor);
      if (!iso) return setMsgPedido({ ok: false, texto: 'Informe a data de nascimento correta (DD/MM/AAAA).' });
      valor = iso;
    }
    if (!valor) return setMsgPedido({ ok: false, texto: 'Informe o valor correto.' });
    if (!motivo.trim()) return setMsgPedido({ ok: false, texto: 'Informe o motivo da correção.' });
    setOcupado(true);
    const r = await chamarApi('POST', '/api/participante/pedidos-de-correcao', { campo, valorNovo: valor, motivo: motivo.trim() });
    setOcupado(false);
    if (!r.ok) return setMsgPedido({ ok: false, texto: r.erro });
    setMsgPedido({ ok: true, texto: 'Pedido enviado. A diretoria vai analisar e você será avisado por e-mail.' });
    setValorNovo(''); setMotivo('');
    void carregarPedidos();
  }

  async function pedirTrocaDeEmail() {
    setMsgEmail(null);
    if (!novoEmail.includes('@')) return setMsgEmail({ ok: false, texto: 'Informe o novo e-mail.' });
    if (!senhaAtual) return setMsgEmail({ ok: false, texto: 'Informe a senha atual.' });
    setOcupado(true);
    const r = await chamarApi<{ mensagem: string }>('POST', '/api/identidade/trocar-email/solicitar', { novoEmail: novoEmail.trim(), senhaAtual });
    setOcupado(false);
    if (!r.ok) return setMsgEmail({ ok: false, texto: r.erro });
    setSenhaAtual('');
    setMsgEmail({ ok: true, texto: r.dados.mensagem });
  }

  return (
    <>
      <p className="aviso info">Os dados abaixo mudam na hora. Nome, data de nascimento e sexo definem a sua categoria: para mudá-los, peça uma correção (mais abaixo) e a diretoria analisa. O CPF só a diretoria corrige: <Link href="/contato">fale com ela</Link>.</p>

      <h3>Identificação</h3>
      <div className="f"><label htmlFor="mc-nome">Nome</label><input id="mc-nome" type="text" value={pessoa.nome} readOnly /></div>
      <div className="cols">
        <div className="f"><label htmlFor="mc-cpf">CPF</label><input id="mc-cpf" type="text" value={pessoa.cpfMascarado} readOnly /></div>
        <div className="f"><label htmlFor="mc-nasc">Nascimento</label><input id="mc-nasc" type="text" value={isoParaBr(pessoa.nascimento)} readOnly /></div>
        <div className="f"><label htmlFor="mc-sexo">Sexo</label><input id="mc-sexo" type="text" value={pessoa.sexo} readOnly /></div>
      </div>

      <h3>Contato</h3>
      <div className="cols">
        <div className="f"><label htmlFor="mc-tel">Telefone</label><input id="mc-tel" type="tel" inputMode="tel" value={telefone} onChange={e => setTelefone(mascaraTelefone(e.target.value))} />
          <label className="cat" htmlFor="mc-tel-wa"><input id="mc-tel-wa" type="checkbox" checked={whats && telefone.replace(/\D/g, '').length > 0} disabled={telefone.replace(/\D/g, '').length === 0} onChange={e => setWhats(e.target.checked)} /> Este telefone é WhatsApp (só quem marca recebe avisos por WhatsApp)</label></div>
        <div className="f"><label htmlFor="mc-email">E-mail da conta</label><input id="mc-email" type="email" value={pessoa.email} readOnly />
          <button className="btn" type="button" onClick={() => { setTrocandoEmail(v => !v); setMsgEmail(null); }}>Alterar e-mail</button></div>
        <div className="f"><label htmlFor="mc-apelido">Apelido</label><input id="mc-apelido" type="text" maxLength={30} value={apelido} onChange={e => setApelido(e.target.value)} /></div>
      </div>
      {trocandoEmail && (
        <div className="card" aria-label="Alterar e-mail">
          <p className="muted small">O link de confirmação vai para o <b>novo</b> e-mail (vale 1 hora) e o e-mail atual recebe um aviso. A troca só vale depois que você abrir o link.</p>
          <div className="cols">
            <div className="f"><label htmlFor="mc-novo-email">Novo e-mail</label><input id="mc-novo-email" type="email" value={novoEmail} onChange={e => setNovoEmail(e.target.value)} /></div>
            <div className="f"><label htmlFor="mc-email-senha">Senha atual</label><input id="mc-email-senha" type="password" autoComplete="current-password" value={senhaAtual} onChange={e => setSenhaAtual(e.target.value)} /></div>
          </div>
          {msgEmail && <p className={`aviso ${msgEmail.ok ? 'ok' : 'bad'}`} role="status">{msgEmail.texto}</p>}
          <button className="btn primary" type="button" disabled={ocupado} onClick={pedirTrocaDeEmail}>Enviar link de confirmação</button>
        </div>
      )}
      <div className="cols">
        <div className="f"><label htmlFor="mc-rg">RG</label><input id="mc-rg" type="text" maxLength={20} value={rg} onChange={e => setRg(e.target.value)} /></div>
        <div className="f"><label htmlFor="mc-insta">Instagram</label><input id="mc-insta" type="text" maxLength={31} placeholder="@usuario" value={instagram} onChange={e => setInstagram(e.target.value)} /></div>
      </div>

      <h3>Endereço</h3>
      <div className="cols">
        <div className="f"><label htmlFor="mc-cep">CEP</label><input id="mc-cep" type="text" inputMode="numeric" placeholder="00000-000" value={cep} onChange={e => void mudarCep(e.target.value)} />{cepMsg && <small className="muted">{cepMsg}</small>}</div>
        <div className="f"><label htmlFor="mc-logr">Logradouro</label><input id="mc-logr" type="text" maxLength={150} value={logradouro} onChange={e => setLogradouro(e.target.value)} /></div>
      </div>
      <div className="cols">
        <div className="f"><label htmlFor="mc-num">Número</label><input id="mc-num" type="text" maxLength={20} value={numero} onChange={e => setNumero(e.target.value)} /></div>
        <div className="f"><label htmlFor="mc-compl">Complemento</label><input id="mc-compl" type="text" maxLength={80} value={complemento} onChange={e => setComplemento(e.target.value)} /></div>
        <div className="f"><label htmlFor="mc-bairro">Bairro</label><input id="mc-bairro" type="text" maxLength={80} value={bairro} onChange={e => setBairro(e.target.value)} /></div>
      </div>
      <div className="cols">
        <div className="f"><label htmlFor="mc-cidade">Cidade</label><input id="mc-cidade" type="text" maxLength={80} value={cidade} onChange={e => setCidade(e.target.value)} /></div>
        <div className="f"><label htmlFor="mc-uf">UF</label><select id="mc-uf" value={uf} onChange={e => setUf(e.target.value)}><option value="">—</option>{UFS.map(u => <option key={u}>{u}</option>)}</select></div>
      </div>

      <h3>Emergência e saúde</h3>
      <p className="muted small">Só a diretoria vê estes dados (nunca aparecem no site) e cada consulta fica registrada.</p>
      <div className="cols">
        <div className="f"><label htmlFor="mc-sangue">Tipo sanguíneo</label>
          <select id="mc-sangue" value={sangue} onChange={e => setSangue(e.target.value)}>{TIPOS_SANGUINEOS.map(([v, r]) => <option key={v} value={v}>{r}</option>)}</select></div>
        <div className="f"><label htmlFor="mc-emerg">Contato de emergência</label><input id="mc-emerg" type="text" maxLength={100} placeholder="Nome (parentesco)" value={emergNome} onChange={e => setEmergNome(e.target.value)} /></div>
        <div className="f"><label htmlFor="mc-emerg-tel">Telefone de emergência</label><input id="mc-emerg-tel" type="tel" inputMode="tel" placeholder="(00) 00000-0000" value={emergTel} onChange={e => setEmergTel(mascaraTelefone(e.target.value))} /></div>
      </div>
      {msg && <p className={`aviso ${msg.ok ? 'ok' : 'bad'}`} role="status">{msg.texto}</p>}
      <button className="btn primary" type="button" disabled={ocupado} onClick={salvar}>Salvar</button>

      <h3 style={{ marginTop: 28 }}>Pedir correção de nome, nascimento ou sexo</h3>
      <p className="muted small">Enquanto a diretoria não responder, o dado continua o mesmo e as suas inscrições não mudam.</p>
      {!pedindo ? (
        <button className="btn" type="button" onClick={() => { setPedindo(true); setMsgPedido(null); }}>Pedir correção</button>
      ) : (
        <div className="card" aria-label="Pedir correção">
          <div className="cols">
            <div className="f"><label htmlFor="pc-campo">O que corrigir</label>
              <select id="pc-campo" value={campo} onChange={e => { setCampo(e.target.value as Pedido['campo']); setValorNovo(''); }}>
                <option value="Nascimento">Data de nascimento</option><option value="Nome">Nome completo</option><option value="Sexo">Sexo</option>
              </select></div>
            <div className="f"><label htmlFor="pc-valor">Valor correto</label>
              {campo === 'Sexo' ? (
                <select id="pc-valor" value={valorNovo} onChange={e => setValorNovo(e.target.value)}><option value="">—</option><option>Masculino</option><option>Feminino</option></select>
              ) : (
                <input id="pc-valor" type="text" inputMode={campo === 'Nascimento' ? 'numeric' : 'text'} maxLength={campo === 'Nome' ? 150 : 10} placeholder={campo === 'Nascimento' ? 'DD/MM/AAAA' : ''}
                  value={valorNovo} onChange={e => setValorNovo(campo === 'Nascimento' ? mascaraData(e.target.value) : e.target.value)} />
              )}</div>
          </div>
          <div className="f"><label htmlFor="pc-motivo">Motivo</label><textarea id="pc-motivo" rows={2} maxLength={300} value={motivo} onChange={e => setMotivo(e.target.value)} /></div>
          {msgPedido && <p className={`aviso ${msgPedido.ok ? 'ok' : 'bad'}`} role="status">{msgPedido.texto}</p>}
          <button className="btn primary" type="button" disabled={ocupado} onClick={pedirCorrecao}>Enviar pedido</button>{' '}
          <button className="btn" type="button" onClick={() => setPedindo(false)}>Fechar</button>
        </div>
      )}
      {pedidos.length > 0 && (
        <>
          <h3>Meus pedidos</h3>
          <div className="tabela-rolavel">
            <table className="tabela">
              <thead><tr><th>Data</th><th>Dado</th><th>De → para</th><th>Situação</th></tr></thead>
              <tbody>
                {pedidos.map(p => (
                  <tr key={p.id}>
                    <td>{p.criadoEm ? isoParaBr(p.criadoEm.slice(0, 10)) : ''}</td>
                    <td>{ROTULO_CAMPO[p.campo]}</td>
                    <td>{valorLegivel(p.campo, p.valorAtual)} → {valorLegivel(p.campo, p.valorNovo)}</td>
                    <td><span className={`st ${CLASSE_SITUACAO[p.situacao]}`}>{ROTULO_SITUACAO[p.situacao]}</span>{p.motivoDaDecisao && <small className="muted"> · {p.motivoDaDecisao}</small>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  );
}
