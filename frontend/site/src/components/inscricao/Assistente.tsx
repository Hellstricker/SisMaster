'use client';

import Link from 'next/link';
import { useCallback, useEffect, useState } from 'react';
import {
  type CategoriaDoFormulario, type InscricaoEnviada, type PessoaDoSite, type Preparo, type ResultadoDoVinculo,
  POSICOES, mascaraCep, cpfValido, dataParaIso, foraDoEsperado, isoParaBr, maiorDeIdade, mascaraCpf, mascaraTelefone,
} from '@/lib/inscricao';
import CampoData from '@/components/CampoData';
import { chamarApi, lerSessao, type SessaoDoSite } from '@/lib/sessao';

const NOMES = ['Seus dados', 'Ficha', 'Categorias', 'Autorizações', 'Revisão', 'Dados complementares'];

const TIPOS_SANGUINEOS: [string, string][] = [
  ['', 'Prefiro não informar'], ['A+', 'A+'], ['A-', 'A−'], ['B+', 'B+'], ['B-', 'B−'], ['AB+', 'AB+'], ['AB-', 'AB−'], ['O+', 'O+'], ['O-', 'O−'], ['NaoSei', 'Não sei'],
];
const UFS = ['AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO'];

type Complementares = {
  rg: string; instagram: string; cep: string; logradouro: string; numero: string; complemento: string; bairro: string; cidade: string; uf: string;
  tipoSanguineo: string; contatoNome: string; contatoTelefone: string; ultimoAno: string;
};
const COMPLEMENTARES_VAZIOS: Complementares = {
  rg: '', instagram: '', cep: '', logradouro: '', numero: '', complemento: '', bairro: '', cidade: '', uf: '', tipoSanguineo: '', contatoNome: '', contatoTelefone: '', ultimoAno: '',
};

type Ficha = { altura: string; peso: string; posicao: string; plano: 'nao' | 'sim'; nomePlano: string };

/** Código do envio: gerado uma vez por temporada e guardado na aba, para o reenvio (recarregar, duplo clique) não duplicar a inscrição. */
function codigoDeEnvio(temporadaId: string): string {
  const chave = `sismaster.inscricao.codigo.${temporadaId}`;
  try {
    const atual = sessionStorage.getItem(chave);
    if (atual) return atual;
    const novo = crypto.randomUUID();
    sessionStorage.setItem(chave, novo);
    return novo;
  } catch {
    return crypto.randomUUID();
  }
}
const limparCodigo = (temporadaId: string) => { try { sessionStorage.removeItem(`sismaster.inscricao.codigo.${temporadaId}`); } catch { /* ok */ } };

export default function Assistente({ temporadaId, versaoTermos }: { temporadaId: string; versaoTermos: string }) {
  const [sessao, setSessao] = useState<SessaoDoSite | null | undefined>(undefined);
  const [preparo, setPreparo] = useState<Preparo | null>(null);
  const [erroCarga, setErroCarga] = useState('');
  const [passo, setPasso] = useState(1);
  const [pessoa, setPessoa] = useState<PessoaDoSite | null>(null);
  const [bloqueio, setBloqueio] = useState<'Bloqueada' | 'Menor' | null>(null);

  // passo 1 (cadastro novo)
  const [nome, setNome] = useState('');
  const [cpf, setCpf] = useState('');
  const [nasc, setNasc] = useState('');
  const [sexo, setSexo] = useState<'Masculino' | 'Feminino'>('Masculino');
  const [telefone, setTelefone] = useState('');
  const [telefoneWhatsapp, setTelefoneWhatsapp] = useState(false);
  const [apelido, setApelido] = useState('');
  // passo 2
  const [ficha, setFicha] = useState<Ficha>({ altura: '', peso: '', posicao: '', plano: 'nao', nomePlano: '' });
  // passo 3 e 4
  const [escolhidas, setEscolhidas] = useState<Set<string>>(new Set());
  const [aceiteDados, setAceiteDados] = useState(false);
  const [aceiteImagem, setAceiteImagem] = useState(false);
  const [indicadoPor, setIndicadoPor] = useState('');
  // passo 6 (opcional): dados complementares
  const [comp, setComp] = useState<Complementares>(COMPLEMENTARES_VAZIOS);
  const [cepMsg, setCepMsg] = useState('');

  /** Com o CEP completo, busca o endereço e preenche só o que ainda está vazio. */
  async function mudarCep(texto: string) {
    const mascarado = mascaraCep(texto);
    setComp(c => ({ ...c, cep: mascarado }));
    setCepMsg('');
    const digitos = mascarado.replace(/\D/g, '');
    if (digitos.length !== 8) return;
    setCepMsg('Buscando o endereço…');
    const r = await chamarApi<{ logradouro?: string; bairro?: string; cidade?: string; uf?: string }>('GET', `/api/cep/${digitos}`);
    if (!r.ok || !r.dados) { setCepMsg('CEP não encontrado: preencha o endereço à mão.'); return; }
    const e = r.dados;
    setComp(c => ({ ...c, logradouro: c.logradouro || e.logradouro || '', bairro: c.bairro || e.bairro || '', cidade: c.cidade || e.cidade || '', uf: c.uf || e.uf || '' }));
    setCepMsg('Endereço preenchido pelo CEP: confira e complete o número.');
  }
  // O que a pessoa quer: jogar (escolhe categorias) ou só se associar (sem categoria nem ficha esportiva).
  const [modo, setModo] = useState<'jogar' | 'associar'>('jogar');

  const [erro, setErro] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [enviada, setEnviada] = useState<InscricaoEnviada | null>(null);

  const carregar = useCallback(async () => {
    const r = await chamarApi<Preparo>('GET', `/api/participante/temporadas/${temporadaId}/inscricao/preparo`);
    if (!r.ok) { setErroCarga(r.erro); if (r.expirou) setSessao(null); return; }
    const p = r.dados;
    setPreparo(p);
    if (p.pessoa) {
      setPessoa(p.pessoa);
      setTelefone(p.pessoa.telefone ?? '');
      setTelefoneWhatsapp(p.pessoa.telefoneWhatsapp ?? false);
      setApelido(p.pessoa.apelido ?? '');
      if (p.pessoa.menor) setBloqueio('Menor');
    }
    const c = p.complementares;
    setComp({
      rg: c?.rg ?? '', instagram: c?.instagram ? `@${c.instagram}` : '', cep: mascaraCep(c?.cep ?? ''), logradouro: c?.logradouro ?? '', numero: c?.numero ?? '',
      complemento: c?.complemento ?? '', bairro: c?.bairro ?? '', cidade: c?.cidade ?? '', uf: c?.uf ?? '', tipoSanguineo: c?.tipoSanguineo ?? '',
      contatoNome: c?.contatoEmergenciaNome ?? '', contatoTelefone: mascaraTelefone(c?.contatoEmergenciaTelefone ?? ''), ultimoAno: p.ultimaFicha?.ultimoAnoBasquete?.toString() ?? '',
    });
    if (p.ultimaFicha) {
      const u = p.ultimaFicha;
      setFicha({ altura: u.alturaCm?.toString() ?? '', peso: u.pesoKg?.toString() ?? '', posicao: u.posicao ?? '', plano: u.possuiPlanoSaude ? 'sim' : 'nao', nomePlano: u.nomePlanoSaude ?? '' });
    }
  }, [temporadaId]);

  useEffect(() => {
    const s = lerSessao();
    setSessao(s);
    if (s) { setNome(s.usuario.nome); void carregar(); }
  }, [carregar]);

  if (sessao === undefined) return <div className="card conta centro"><p>Carregando…</p></div>;
  if (!sessao) {
    return (
      <div className="card conta centro">
        <h1>Inscrição</h1>
        <p className="muted">Para se inscrever você precisa de uma conta.</p>
        <Link className="btn primary block" href={`/entrar?voltar=${encodeURIComponent(`/inscricao/${temporadaId}`)}`}>Entrar ou criar conta</Link>
      </div>
    );
  }
  if (erroCarga) return <div className="card conta"><p className="aviso bad" role="alert">{erroCarga}</p><Link className="btn block" href="/">Voltar ao início</Link></div>;
  if (!preparo) return <div className="card conta centro"><p>Carregando…</p></div>;

  const t = preparo.temporada;
  const titulo = `${t.campeonato} · ${t.ano}`;
  const soAssociacao = modo === 'associar';
  // Torneio aberto não tem associação; quem já tem inscrição ativa na temporada, ou já é associado no período, não pede só associação.
  const podeSoAssociacao = !t.aberta && !preparo.inscricaoAtiva && !preparo.jaAssociadoNoPeriodo;

  if (!t.abertas) {
    return (
      <div className="card conta centro">
        <h1>Inscrições encerradas</h1>
        <p>{titulo}</p>
        <p className="muted">As inscrições desta temporada não estão abertas no momento.</p>
        <Link className="btn block" href="/">Voltar ao início</Link>
      </div>
    );
  }

  if (preparo.associacaoAtiva) {
    return (
      <div className="card conta centro">
        <h1>Você já tem uma inscrição de associação</h1>
        <p>{titulo}</p>
        <p className="muted">Acompanhe em Minhas inscrições. Para passar a participar do campeonato, fale com a diretoria.</p>
        <Link className="btn primary block" href="/minhas-inscricoes">Minhas inscrições</Link>
        <Link className="btn block" href="/contato">Falar com a diretoria</Link>
      </div>
    );
  }

  // ---------- passo 1: dados ----------

  async function continuarDados() {
    setErro('');
    if (pessoa) {
      // cadastro já ligado: só o telefone pode mudar
      setOcupado(true);
      const r = await chamarApi<ResultadoDoVinculo>('POST', '/api/participante/vinculo', { nome: pessoa.nome, cpf: '', nascimento: pessoa.nascimento, sexo: pessoa.sexo, telefone, telefoneWhatsapp: telefone.replace(/\D/g, '').length > 0 && telefoneWhatsapp, apelido: apelido.trim() });
      setOcupado(false);
      if (!r.ok) return setErro(r.erro);
      if (r.dados.situacao === 'Menor') return setBloqueio('Menor');
      if (r.dados.pessoa) setPessoa(r.dados.pessoa);
      return setPasso(soAssociacao ? 6 : 2);
    }
    if (nome.trim().length < 3) return setErro('Informe o nome completo.');
    if (!cpfValido(cpf)) return setErro('CPF inválido. Confira os 11 números.');
    const iso = dataParaIso(nasc);
    if (!iso) return setErro('Informe uma data de nascimento válida (DD/MM/AAAA).');
    if (!maiorDeIdade(iso)) return setBloqueio('Menor');
    setOcupado(true);
    const r = await chamarApi<ResultadoDoVinculo>('POST', '/api/participante/vinculo', { nome: nome.trim(), cpf, nascimento: iso, sexo, telefone: telefone.trim() || null, telefoneWhatsapp: telefone.replace(/\D/g, '').length > 0 && telefoneWhatsapp, apelido: apelido.trim() || null });
    setOcupado(false);
    if (!r.ok) return setErro(r.erro);
    if (r.dados.situacao !== 'Vinculada' || !r.dados.pessoa) return setBloqueio(r.dados.situacao === 'Menor' ? 'Menor' : 'Bloqueada');
    setPessoa(r.dados.pessoa);
    setPasso(soAssociacao ? 6 : 2);
  }

  // ---------- passo 2: ficha ----------

  function continuarFicha() {
    setErro('');
    const a = ficha.altura.trim() === '' ? null : Number(ficha.altura);
    const p = ficha.peso.trim() === '' ? null : Number(ficha.peso);
    if (a !== null && (!Number.isInteger(a) || a < 100 || a > 260)) return setErro('A altura deve estar entre 100 e 260 cm.');
    if (p !== null && (!Number.isInteger(p) || p < 30 || p > 250)) return setErro('O peso deve estar entre 30 e 250 kg.');
    if (ficha.plano === 'sim' && !ficha.nomePlano.trim()) return setErro('Informe o nome do plano de saúde.');
    setPasso(3);
  }

  // ---------- passo 3: categorias ----------

  const alertas = (c: CategoriaDoFormulario) => (pessoa ? foraDoEsperado(c, pessoa.nascimento, pessoa.sexo, t.ano) : []);

  function continuarCategorias() {
    setErro('');
    if (escolhidas.size === 0) return setErro('Escolha ao menos uma categoria.');
    setPasso(6);
  }

  // ---------- passo 6: dados complementares (opcionais) ----------

  function continuarComplementares() {
    setErro('');
    if (comp.cep && comp.cep.replace(/\D/g, '').length !== 8) return setErro('CEP incompleto: são 8 números.');
    if (comp.contatoTelefone && ![10, 11].includes(comp.contatoTelefone.replace(/\D/g, '').length)) return setErro('Telefone de emergência incompleto: informe o DDD e o número.');
    if (comp.instagram && !/^@?[A-Za-z0-9._]{1,30}$/.test(comp.instagram.trim())) return setErro('Instagram: informe só o usuário, como @usuario.');
    const ano = Number(comp.ultimoAno);
    if (!soAssociacao && comp.ultimoAno && (comp.ultimoAno.length !== 4 || ano < 1930 || ano > new Date().getFullYear())) return setErro(`Último ano jogando basquete: informe um ano entre 1930 e ${new Date().getFullYear()}.`);
    setPasso(4);
  }

  // ---------- envio ----------

  async function enviar() {
    setErro('');
    setOcupado(true);
    const r = await chamarApi<InscricaoEnviada>('POST', '/api/participante/inscricoes', {
      temporadaId,
      codigoDeEnvio: codigoDeEnvio(temporadaId),
      alturaCm: soAssociacao || ficha.altura.trim() === '' ? null : Number(ficha.altura),
      pesoKg: soAssociacao || ficha.peso.trim() === '' ? null : Number(ficha.peso),
      posicao: soAssociacao ? null : ficha.posicao || null,
      possuiPlanoSaude: !soAssociacao && ficha.plano === 'sim',
      nomePlanoSaude: !soAssociacao && ficha.plano === 'sim' ? ficha.nomePlano.trim() : null,
      aceiteDados, aceiteImagem, versaoTermos,
      categoriaIds: soAssociacao ? [] : [...escolhidas],
      soAssociacao,
      indicadoPor: !soAssociacao && t.indicacaoHabilitada && indicadoPor.trim() ? indicadoPor.trim() : null,
      // O que ficar vazio não apaga o que já está cadastrado.
      complementares: {
        rg: comp.rg.trim() || null, instagram: comp.instagram.trim().replace(/^@/, '') || null, cep: comp.cep.replace(/\D/g, '') || null,
        logradouro: comp.logradouro.trim() || null, numero: comp.numero.trim() || null, complemento: comp.complemento.trim() || null,
        bairro: comp.bairro.trim() || null, cidade: comp.cidade.trim() || null, uf: comp.uf || null, tipoSanguineo: comp.tipoSanguineo || null,
        contatoEmergenciaNome: comp.contatoNome.trim() || null, contatoEmergenciaTelefone: comp.contatoTelefone.replace(/\D/g, '') || null,
      },
      ultimoAnoBasquete: !soAssociacao && comp.ultimoAno ? Number(comp.ultimoAno) : null,
    });
    setOcupado(false);
    if (!r.ok) return setErro(r.erro);
    limparCodigo(temporadaId);
    setEnviada(r.dados);
  }

  // ---------- telas ----------

  if (enviada) {
    const quando = new Date(enviada.enviadaEm);
    return (
      <div className="card conta centro">
        <div className="icone" aria-hidden="true">✅</div>
        <h1>Inscrição enviada!</h1>
        <div className="proto" data-testid="protocolo">Protocolo #{enviada.protocolo}</div>
        <p className="muted">Enviada em {quando.toLocaleDateString('pt-BR')} às {quando.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}. Guarde o número do protocolo.</p>
        <p>Enviamos uma cópia para <b>{sessao.usuario.email}</b>. A diretoria vai analisar o pedido; você será avisado a cada mudança de situação.</p>
        <Link className="btn primary block" href="/">Voltar ao início</Link>
      </div>
    );
  }

  if (bloqueio) {
    return (
      <div className="card conta">
        <h1>Inscrição — {titulo}</h1>
        {bloqueio === 'Menor' ? (
          <p className="aviso warn"><b>Inscrição de menor de 18 anos</b> é feita pela diretoria, com a autorização do responsável. Fale com a associação (veja em <Link href="/contato">Contato</Link>).</p>
        ) : (
          <p className="aviso bad" role="alert"><b>Não conseguimos continuar a inscrição online.</b> Já existe um cadastro com este CPF que não está ligado a esta conta. Fale com a diretoria (veja em <Link href="/contato">Contato</Link>): ela faz a ligação e você volta para concluir. Por segurança, não mostramos dados do cadastro.</p>
        )}
        <Link className="btn block" href="/">Voltar ao início</Link>
      </div>
    );
  }

  // Só associação pula a ficha esportiva e as categorias.
  const ordem = soAssociacao ? [1, 6, 4, 5] : [1, 2, 3, 6, 4, 5];

  return (
    <>
      <div className="passos" aria-label="Passos da inscrição">
        {ordem.map((n, i) => <span key={n} className={ordem.indexOf(passo) > i ? 'ok' : n === passo ? 'on' : ''}>{i + 1} {NOMES[n - 1]}</span>)}
      </div>
      <div className="card conta">
        <p className="small muted" style={{ margin: '0 0 6px' }}>Inscrição · {titulo} · até {t.dataFimInscricoes.slice(0, 10).split('-').reverse().join('/')}</p>
        {erro && <p className="aviso bad" role="alert">{erro}</p>}

        {passo === 1 && (
          <>
            <h1>Seus dados</h1>
            {podeSoAssociacao && (
              <fieldset className="f" style={{ border: 0, padding: 0, margin: '0 0 12px' }}>
                <legend><b>O que você quer fazer?</b></legend>
                <label className="cat"><input type="radio" name="a-modo" checked={modo === 'jogar'} onChange={() => setModo('jogar')} />
                  <span><b>Quero jogar</b><small>Escolher as categorias do campeonato.</small></span></label>
                <label className="cat"><input type="radio" name="a-modo" checked={modo === 'associar'} onChange={() => setModo('associar')} />
                  <span><b>Quero apenas me associar</b><small>Sem jogar. Depois da aprovação você paga a taxa de inscrição da temporada e o processo termina aí.</small></span></label>
              </fieldset>
            )}
            {pessoa ? (
              <>
                <p className="aviso info">Encontramos o seu cadastro na associação. Nome, CPF, nascimento e sexo vêm do cadastro e não mudam aqui; para corrigir, fale com a diretoria. Só o telefone e o apelido podem ser atualizados.</p>
                <div className="f"><label htmlFor="r-nome">Nome completo</label><input id="r-nome" type="text" value={pessoa.nome} readOnly /></div>
                <div className="g2">
                  <div className="f"><label htmlFor="r-cpf">CPF</label><input id="r-cpf" type="text" value={pessoa.cpfMascarado} readOnly /></div>
                  <div className="f"><label htmlFor="r-nasc">Data de nascimento</label><input id="r-nasc" type="text" value={isoParaBr(pessoa.nascimento)} readOnly /></div>
                </div>
                <div className="g2">
                  <div className="f"><label htmlFor="r-sexo">Sexo</label><input id="r-sexo" type="text" value={pessoa.sexo} readOnly /></div>
                  <div className="f"><label htmlFor="a-tel">Telefone</label><input id="a-tel" type="text" inputMode="tel" value={telefone} onChange={e => setTelefone(mascaraTelefone(e.target.value))} />
                    <label className="cat" htmlFor="a-tel-wa"><input id="a-tel-wa" type="checkbox" checked={telefoneWhatsapp && telefone.replace(/\D/g, '').length > 0} disabled={telefone.replace(/\D/g, '').length === 0} onChange={e => setTelefoneWhatsapp(e.target.checked)} /> Este telefone é WhatsApp (só quem marca recebe avisos por WhatsApp)</label></div>
                </div>
                <div className="f"><label htmlFor="a-apelido">Apelido <small>(opcional)</small></label><input id="a-apelido" type="text" maxLength={30} value={apelido} onChange={e => setApelido(e.target.value)} /><span className="hint">Como você é chamado na quadra. Por enquanto só a diretoria vê.</span></div>
              </>
            ) : (
              <>
                <p className="muted">Confira seus dados: eles identificam você nas súmulas e nas categorias.</p>
                <div className="f"><label htmlFor="a-nome">Nome completo</label><input id="a-nome" type="text" autoComplete="name" value={nome} onChange={e => setNome(e.target.value)} /></div>
                <div className="g2">
                  <div className="f"><label htmlFor="a-cpf">CPF</label><input id="a-cpf" type="text" inputMode="numeric" value={cpf} onChange={e => setCpf(mascaraCpf(e.target.value))} /><span className="hint">Usamos o CPF para reconhecer seu cadastro e evitar duplicidade.</span></div>
                  <div className="f"><label htmlFor="a-nasc">Data de nascimento</label><CampoData id="a-nasc" valor={nasc} aoMudar={setNasc} /></div>
                </div>
                <div className="g2">
                  <div className="f"><label htmlFor="a-sexo">Sexo</label><select id="a-sexo" value={sexo} onChange={e => setSexo(e.target.value as 'Masculino' | 'Feminino')}><option>Masculino</option><option>Feminino</option></select><span className="hint">Usado para a elegibilidade nas categorias.</span></div>
                  <div className="f"><label htmlFor="a-tel">Telefone</label><input id="a-tel" type="text" inputMode="tel" value={telefone} onChange={e => setTelefone(mascaraTelefone(e.target.value))} />
                    <label className="cat" htmlFor="a-tel-wa"><input id="a-tel-wa" type="checkbox" checked={telefoneWhatsapp && telefone.replace(/\D/g, '').length > 0} disabled={telefone.replace(/\D/g, '').length === 0} onChange={e => setTelefoneWhatsapp(e.target.checked)} /> Este telefone é WhatsApp (só quem marca recebe avisos por WhatsApp)</label></div>
                </div>
                <div className="f"><label htmlFor="a-apelido">Apelido <small>(opcional)</small></label><input id="a-apelido" type="text" maxLength={30} value={apelido} onChange={e => setApelido(e.target.value)} /><span className="hint">Como você é chamado na quadra. Por enquanto só a diretoria vê.</span></div>
              </>
            )}
            <div className="f"><label htmlFor="a-email">E-mail da conta</label><input id="a-email" type="email" value={sessao.usuario.email} readOnly /><span className="hint">É o e-mail da sua conta; ele não muda aqui.</span></div>
            <div className="acoes"><Link className="btn" href="/">Cancelar</Link><button className="btn primary" onClick={continuarDados} disabled={ocupado}>{ocupado ? 'Verificando...' : 'Continuar'}</button></div>
          </>
        )}

        {passo === 2 && (
          <>
            <h1>Ficha esportiva</h1>
            <p className="muted">{preparo.ultimaFicha ? 'Preenchemos com a ficha da sua última inscrição: confirme ou ajuste.' : 'Tudo opcional, exceto o plano de saúde. Ajuda a diretoria e a mesa de jogo.'}</p>
            <div className="g2">
              <div className="f"><label htmlFor="a-alt">Altura (cm)</label><input id="a-alt" type="text" inputMode="numeric" value={ficha.altura} onChange={e => setFicha({ ...ficha, altura: e.target.value.replace(/\D/g, '').slice(0, 3) })} /></div>
              <div className="f"><label htmlFor="a-peso">Peso (kg)</label><input id="a-peso" type="text" inputMode="numeric" value={ficha.peso} onChange={e => setFicha({ ...ficha, peso: e.target.value.replace(/\D/g, '').slice(0, 3) })} /></div>
            </div>
            <div className="f"><label htmlFor="a-pos">Posição</label>
              <select id="a-pos" value={ficha.posicao} onChange={e => setFicha({ ...ficha, posicao: e.target.value })}><option value="">Não informar</option>{POSICOES.map(p => <option key={p}>{p}</option>)}</select></div>
            <div className="f"><label htmlFor="a-plano">Possui plano de saúde?</label>
              <select id="a-plano" value={ficha.plano} onChange={e => setFicha({ ...ficha, plano: e.target.value as 'nao' | 'sim' })}><option value="nao">Não</option><option value="sim">Sim</option></select></div>
            {ficha.plano === 'sim' && <div className="f"><label htmlFor="a-nplano">Qual plano?</label><input id="a-nplano" type="text" maxLength={100} value={ficha.nomePlano} onChange={e => setFicha({ ...ficha, nomePlano: e.target.value })} /></div>}
            <div className="acoes"><button className="btn" onClick={() => setPasso(1)}>Voltar</button><button className="btn primary" onClick={continuarFicha}>Continuar</button></div>
          </>
        )}

        {passo === 3 && pessoa && (
          <>
            <h1>Categorias</h1>
            <p className="muted">Idade considerada na temporada: <b>{t.ano - Number(pessoa.nascimento.slice(0, 4))} anos</b> ({t.ano} − {pessoa.nascimento.slice(0, 4)}). Você pode pedir mais de uma categoria.</p>
            {preparo.categorias.map(c => {
              const motivos = alertas(c);
              const ja = c.jaPedida !== null;
              return (
                <label key={c.id} className={`cat ${ja ? 'dis' : ''}`}>
                  <input type="checkbox" disabled={ja} checked={escolhidas.has(c.id)}
                    onChange={e => setEscolhidas(prev => { const n = new Set(prev); if (e.target.checked) n.add(c.id); else n.delete(c.id); return n; })} />
                  <span>
                    <b>{c.nome}{motivos.length > 0 && !ja && <span className="tag">fora do esperado</span>}{ja && <span className="tag dis">já pedida</span>}</b>
                    <small>{c.sexo ?? 'Misto'} · a partir de {c.idadeMinima} anos{motivos.length > 0 && !ja ? ` — ${motivos.join('; ')}: você pode pedir; a diretoria decide` : ''}</small>
                    {ja && <small>Você já tem um pedido ativo nesta categoria (protocolo #{c.jaPedida}).</small>}
                  </span>
                </label>
              );
            })}
            {t.indicacaoHabilitada && (
              <div className="f" style={{ marginTop: 16 }}>
                <label htmlFor="a-indicou">Quem indicou você? <span className="muted">(opcional)</span></label>
                <input id="a-indicou" type="text" maxLength={150} value={indicadoPor} placeholder="Nome de quem indicou" onChange={e => setIndicadoPor(e.target.value)} />
                <small className="muted">
                  Se um atleta da associação indicou você, escreva o nome dele. A diretoria confere.
                  {t.indicacaoPercentual ? ` Quem indica ganha ${String(t.indicacaoPercentual).replace('.', ',')}% de desconto por indicação${t.indicacaoLimitePercentual ? `, até ${String(t.indicacaoLimitePercentual).replace('.', ',')}%` : ''}.` : ''}
                </small>
                <p className="aviso warn">O desconto de quem indicou você só vale depois que você pagar a taxa de inscrição.</p>
              </div>
            )}
            <div className="acoes"><button className="btn" onClick={() => setPasso(2)}>Voltar</button><button className="btn primary" onClick={continuarCategorias}>Continuar</button></div>
          </>
        )}

        {passo === 6 && (
          <>
            <h1>Dados complementares</h1>
            <p className="muted">Opcional. Ajudam a associação no cadastro e em caso de emergência. <b>Só a diretoria vê</b> esses dados (nunca aparecem no site) e eles já vêm preenchidos na sua próxima inscrição, onde você pode corrigi-los.</p>
            <div className="g2">
              <div className="f"><label htmlFor="a-rg">RG <small className="muted">(opcional)</small></label><input id="a-rg" type="text" maxLength={20} value={comp.rg} onChange={e => setComp({ ...comp, rg: e.target.value })} /></div>
              <div className="f"><label htmlFor="a-insta">Instagram <small className="muted">(opcional)</small></label><input id="a-insta" type="text" maxLength={31} placeholder="@usuario" value={comp.instagram} onChange={e => setComp({ ...comp, instagram: e.target.value })} /></div>
            </div>
            <div className="g2">
              <div className="f"><label htmlFor="a-cep">CEP <small className="muted">(opcional)</small></label><input id="a-cep" type="text" inputMode="numeric" placeholder="00000-000" value={comp.cep} onChange={e => void mudarCep(e.target.value)} />{cepMsg && <small className="muted" role="status" data-testid="a-cep-msg">{cepMsg}</small>}</div>
              <div className="f"><label htmlFor="a-cidade">Cidade</label><input id="a-cidade" type="text" maxLength={80} value={comp.cidade} onChange={e => setComp({ ...comp, cidade: e.target.value })} /></div>
            </div>
            <div className="f"><label htmlFor="a-logr">Logradouro</label><input id="a-logr" type="text" maxLength={150} placeholder="Rua, avenida..." value={comp.logradouro} onChange={e => setComp({ ...comp, logradouro: e.target.value })} /></div>
            <div className="g2">
              <div className="f"><label htmlFor="a-num">Número</label><input id="a-num" type="text" maxLength={20} value={comp.numero} onChange={e => setComp({ ...comp, numero: e.target.value })} /></div>
              <div className="f"><label htmlFor="a-compl">Complemento</label><input id="a-compl" type="text" maxLength={80} value={comp.complemento} onChange={e => setComp({ ...comp, complemento: e.target.value })} /></div>
            </div>
            <div className="g2">
              <div className="f"><label htmlFor="a-bairro">Bairro</label><input id="a-bairro" type="text" maxLength={80} value={comp.bairro} onChange={e => setComp({ ...comp, bairro: e.target.value })} /></div>
              <div className="f"><label htmlFor="a-uf">UF</label>
                <select id="a-uf" value={comp.uf} onChange={e => setComp({ ...comp, uf: e.target.value })}><option value="">—</option>{UFS.map(u => <option key={u}>{u}</option>)}</select></div>
            </div>
            <div className="f"><label htmlFor="a-sangue">Tipo sanguíneo <small className="muted">(opcional)</small></label>
              <select id="a-sangue" value={comp.tipoSanguineo} onChange={e => setComp({ ...comp, tipoSanguineo: e.target.value })}>{TIPOS_SANGUINEOS.map(([v, r]) => <option key={v} value={v}>{r}</option>)}</select></div>
            <div className="g2">
              <div className="f"><label htmlFor="a-emerg">Contato em caso de emergência <small className="muted">(opcional)</small></label><input id="a-emerg" type="text" maxLength={100} placeholder="Nome (parentesco)" value={comp.contatoNome} onChange={e => setComp({ ...comp, contatoNome: e.target.value })} /></div>
              <div className="f"><label htmlFor="a-emerg-tel">Telefone de emergência</label><input id="a-emerg-tel" type="text" inputMode="tel" placeholder="(00) 00000-0000" value={comp.contatoTelefone} onChange={e => setComp({ ...comp, contatoTelefone: mascaraTelefone(e.target.value) })} /></div>
            </div>
            {!soAssociacao && <div className="f"><label htmlFor="a-ano">Último ano em que jogou basquete <small className="muted">(opcional)</small></label><input id="a-ano" type="text" inputMode="numeric" maxLength={4} placeholder="AAAA" value={comp.ultimoAno} onChange={e => setComp({ ...comp, ultimoAno: e.target.value.replace(/\D/g, '').slice(0, 4) })} /></div>}
            <div className="acoes"><button className="btn" onClick={() => setPasso(soAssociacao ? 1 : 3)}>Voltar</button><button className="btn primary" onClick={continuarComplementares}>Continuar</button></div>
          </>
        )}

        {passo === 4 && (
          <>
            <h1>Autorizações</h1>
            <p className="muted">As duas são necessárias para participar. Ficam registradas com data, hora e a versão do texto ({versaoTermos}).</p>
            <label className="cat"><input type="checkbox" checked={aceiteDados} onChange={e => setAceiteDados(e.target.checked)} />
              <span><b>Tratamento dos meus dados pessoais (LGPD)</b><small>Autorizo a associação a tratar os dados informados para analisar a inscrição, organizar campeonatos, súmulas e estatísticas, e entrar em contato comigo. <Link href="/privacidade" target="_blank">Política de privacidade</Link></small></span></label>
            <label className="cat"><input type="checkbox" checked={aceiteImagem} onChange={e => setAceiteImagem(e.target.checked)} />
              <span><b>Uso da minha imagem e dados para divulgação</b><small>Autorizo a divulgar meu nome, fotos, vídeos, resultados e estatísticas esportivas no site e nas redes da associação, no contexto esportivo e institucional. <Link href="/termos" target="_blank">Termos de uso</Link></small></span></label>
            <div className="acoes"><button className="btn" onClick={() => setPasso(6)}>Voltar</button>
              <button className="btn primary" onClick={() => { setErro(''); if (!aceiteDados || !aceiteImagem) return setErro('Marque as duas autorizações para continuar.'); setPasso(5); }}>Continuar</button></div>
          </>
        )}

        {passo === 5 && pessoa && (
          <>
            <h1>Revise e envie</h1>
            <dl className="rev">
              <dt>Campeonato</dt><dd>{titulo}</dd>
              <dt>Nome</dt><dd>{pessoa.nome}</dd>
              <dt>CPF</dt><dd>{pessoa.cpfMascarado}</dd>
              <dt>Nascimento</dt><dd>{isoParaBr(pessoa.nascimento)} ({t.ano - Number(pessoa.nascimento.slice(0, 4))} anos em {t.ano})</dd>
              <dt>Contato</dt><dd>{sessao.usuario.email}{telefone ? ` · ${telefone}` : ''}</dd>
              {soAssociacao ? <><dt>Tipo</dt><dd>Só associação (sem categoria)</dd></> : <>
              <dt>Ficha</dt><dd>{[ficha.altura && `${ficha.altura} cm`, ficha.peso && `${ficha.peso} kg`, ficha.posicao, ficha.plano === 'sim' ? `Plano: ${ficha.nomePlano}` : 'Sem plano de saúde'].filter(Boolean).join(' · ')}</dd>
              <dt>Categorias</dt><dd>{preparo.categorias.filter(c => escolhidas.has(c.id)).map(c => c.nome).join(', ')}</dd>
              </>}
              {!soAssociacao && t.indicacaoHabilitada && indicadoPor.trim() && <><dt>Indicado por</dt><dd>{indicadoPor.trim()}</dd></>}
              <dt>Dados complementares</dt><dd>{Object.entries(comp).some(([k, v]) => v && (k !== 'ultimoAno' || !soAssociacao)) ? 'Informados (só a diretoria vê)' : 'Não informados'}</dd>
              <dt>Autorizações</dt><dd>Dados (LGPD) ✓ · Imagem e divulgação ✓</dd>
            </dl>
            {!soAssociacao && preparo.categorias.filter(c => escolhidas.has(c.id)).flatMap(c => alertas(c).map(m => <p className="aviso warn" key={c.id}>{c.nome}: {m}. A diretoria decide se aceita.</p>))}
            <p className="muted small">Ao enviar, a diretoria analisa o pedido. <b>Nada é cobrado agora</b>: se for aprovado, você recebe as instruções de pagamento da taxa pela associação.{soAssociacao ? ' Com a taxa paga, sua associação neste período está efetivada.' : ''}</p>
            <div className="acoes"><button className="btn" onClick={() => setPasso(4)}>Voltar</button><button className="btn primary" onClick={enviar} disabled={ocupado}>{ocupado ? 'Enviando...' : soAssociacao ? 'Enviar pedido de associação' : 'Enviar inscrição'}</button></div>
          </>
        )}
      </div>
    </>
  );
}
