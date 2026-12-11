import { useMemo, useState } from 'react';
import type { Sexo } from '../../api/categorias';
import { enviarInscricao } from '../../api/inscricoes';
import type { TemporadaCategoria } from '../../api/temporadas';
import DataInput, { dataValida, ddmmParaIso } from '../../components/DataInput/DataInput';
import { aplicarMascaraCpf, aplicarMascaraTelefone, formatarMoeda } from '../../utils/formatacao';
import CamposComplementares, { COMPLEMENTARES_VAZIOS, type ComplementaresForm, complementaresDaNovaInscricao, validarComplementares } from './CamposComplementares';
import Modal from './Modal';
import styles from './Inscricoes.module.css';

interface Props {
  temporadaId: string;
  anoTemporada: number;
  categorias: TemporadaCategoria[];
  categoriasIniciais: string[];
  /** A temporada tem desconto por indicação: mostra o campo "Quem indicou". */
  comIndicacao?: boolean;
  /** Torneio aberto não tem associação: a opção "Só associação" some. */
  torneioAberto?: boolean;
  onFechar: () => void;
  onEnviado: () => void;
}

const POSICOES = ['Armador', 'Ala Armador', 'Ala', 'Ala Pivô', 'Pivô'];

export default function ModalNovaInscricao({ temporadaId, anoTemporada, categorias, categoriasIniciais, comIndicacao, torneioAberto, onFechar, onEnviado }: Props) {
  const [form, setForm] = useState({
    nome: '', cpf: '', nascimento: '', sexo: 'Masculino' as Sexo, email: '', telefone: '', telefoneWhatsapp: false, apelido: '',
    alturaCm: '', pesoKg: '', posicao: '', possuiPlano: false, nomePlano: '', lgpd: false, indicadoPor: '',
  });
  const [complementares, setComplementares] = useState<ComplementaresForm>(COMPLEMENTARES_VAZIOS);
  const [selecionadas, setSelecionadas] = useState<string[]>(categoriasIniciais);
  // Só associação: a pessoa se associa na temporada sem jogar (sem categoria nem dados de atleta).
  const [soAssociacao, setSoAssociacao] = useState(false);
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  function campo<K extends keyof typeof form>(k: K, v: (typeof form)[K]) {
    setForm(p => ({ ...p, [k]: v }));
    setErro('');
  }

  // Avisos de "fora do esperado" (a diretoria decide na aprovação; o candidato não justifica)
  const avisos = useMemo(() => {
    if (!dataValida(form.nascimento, 1900, anoTemporada)) return [];
    const idade = anoTemporada - Number(form.nascimento.slice(6));
    return categorias
      .filter(c => selecionadas.includes(c.id))
      .flatMap(c => {
        const a: string[] = [];
        if (!c.aceitaAbaixoIdadeMinima && idade < c.idadeMinima) a.push(`${c.nome}: ${idade} anos (mínimo ${c.idadeMinima})`);
        if (c.sexo && c.sexo !== form.sexo) a.push(`${c.nome}: categoria ${c.sexo.toLowerCase()}`);
        return a;
      });
  }, [form.nascimento, form.sexo, selecionadas, categorias, anoTemporada]);

  function alternar(id: string) {
    setSelecionadas(p => (p.includes(id) ? p.filter(x => x !== id) : [...p, id]));
    setErro('');
  }

  async function enviar() {
    if (form.nome.trim().length < 3) { setErro('Informe o nome completo.'); return; }
    if (form.cpf.replace(/\D/g, '').length !== 11) { setErro('CPF deve ter 11 dígitos.'); return; }
    if (!dataValida(form.nascimento, 1900, anoTemporada)) { setErro('Informe a data de nascimento (DD/MM/AAAA).'); return; }
    if (!form.email.includes('@')) { setErro('Informe um e-mail válido.'); return; }
    const digitosTel = form.telefone.replace(/\D/g, '');
    if (digitosTel && digitosTel.length < 10) { setErro('Telefone incompleto: informe o DDD e o número.'); return; }
    if (!soAssociacao && selecionadas.length === 0) { setErro('Escolha ao menos uma categoria.'); return; }
    if (!soAssociacao && form.possuiPlano && !form.nomePlano.trim()) { setErro('Informe o nome do plano de saúde.'); return; }
    const problemaComplementar = validarComplementares(complementares, !soAssociacao);
    if (problemaComplementar) { setErro(problemaComplementar); return; }
    if (!form.lgpd) { setErro('O consentimento LGPD é obrigatório.'); return; }

    setSalvando(true);
    try {
      await enviarInscricao({
        temporadaId,
        nome: form.nome.trim(),
        cpf: form.cpf,
        nascimento: ddmmParaIso(form.nascimento),
        sexo: form.sexo,
        email: form.email.trim(),
        telefone: form.telefone.replace(/\D/g, '') || undefined,
        telefoneWhatsapp: !!form.telefone.replace(/\D/g, '') && form.telefoneWhatsapp,
        apelido: form.apelido.trim() || undefined,
        alturaCm: !soAssociacao && form.alturaCm ? Number(form.alturaCm) : undefined,
        pesoKg: !soAssociacao && form.pesoKg ? Number(form.pesoKg) : undefined,
        posicao: !soAssociacao ? form.posicao || undefined : undefined,
        possuiPlanoSaude: !soAssociacao && form.possuiPlano,
        nomePlanoSaude: !soAssociacao && form.possuiPlano ? form.nomePlano.trim() : undefined,
        consentimentoLgpd: form.lgpd,
        temporadaCategoriaIds: soAssociacao ? [] : selecionadas,
        soAssociacao: soAssociacao || undefined,
        indicadoPorTexto: comIndicacao && !soAssociacao && form.indicadoPor.trim() ? form.indicadoPor.trim() : undefined,
        ...complementaresDaNovaInscricao(soAssociacao ? { ...complementares, ultimoAno: '' } : complementares),
      });
      onEnviado();
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao enviar inscrição.');
    } finally {
      setSalvando(false);
    }
  }

  return (
    <Modal titulo="Nova inscrição" largo erro={erro} salvando={salvando} rotuloConfirmar="Enviar inscrição" onConfirmar={enviar} onFechar={onFechar}>
      {!torneioAberto && (
        <fieldset className={styles.fieldset}>
          <legend className={styles.legenda}>O que a pessoa quer</legend>
          <label className={styles.catOpt}>
            <input type="radio" name="n-tipo" checked={!soAssociacao} onChange={() => setSoAssociacao(false)} />
            <span><b>Participar do campeonato</b> <span className={styles.catMeta}>· escolhe uma ou mais categorias</span></span>
          </label>
          <label className={styles.catOpt}>
            <input type="radio" name="n-tipo" checked={soAssociacao} onChange={() => setSoAssociacao(true)} />
            <span><b>Só associação</b> <span className={styles.catMeta}>· associada na temporada, sem jogar; paga a taxa de inscrição e o processo termina</span></span>
          </label>
        </fieldset>
      )}

      <div className={styles.grid}>
        <div className={`${styles.field} ${styles.cheio}`}>
          <label htmlFor="n-cpf">CPF</label>
          <input id="n-cpf" className={styles.input} inputMode="numeric" placeholder="000.000.000-00" value={form.cpf}
            onChange={e => campo('cpf', aplicarMascaraCpf(e.target.value))} />
          <span className={styles.mutado}>Se a pessoa já existir (por CPF), o cadastro dela é reaproveitado.</span>
        </div>
        <div className={`${styles.field} ${styles.cheio}`}>
          <label htmlFor="n-nome">Nome completo</label>
          <input id="n-nome" className={styles.input} value={form.nome} onChange={e => campo('nome', e.target.value)} />
        </div>
        <div className={`${styles.field} ${styles.cheio}`}>
          <label htmlFor="n-apelido">Apelido <small>(opcional)</small></label>
          <input id="n-apelido" className={styles.input} maxLength={30} value={form.apelido} onChange={e => campo('apelido', e.target.value)} />
        </div>
        <div className={styles.field}>
          <label htmlFor="n-nasc">Nascimento</label>
          <DataInput id="n-nasc" value={form.nascimento} onChange={v => campo('nascimento', v)} anoMin={1900} anoMax={anoTemporada} />
        </div>
        <div className={styles.field}>
          <label htmlFor="n-sexo">Sexo</label>
          <select id="n-sexo" className={styles.select} value={form.sexo} onChange={e => campo('sexo', e.target.value as Sexo)}>
            <option value="Masculino">Masculino</option>
            <option value="Feminino">Feminino</option>
          </select>
        </div>
        <div className={styles.field}>
          <label htmlFor="n-email">E-mail</label>
          <input id="n-email" className={styles.input} type="email" value={form.email} onChange={e => campo('email', e.target.value)} />
        </div>
        <div className={styles.field}>
          <label htmlFor="n-tel">Telefone</label>
          <input id="n-tel" className={styles.input} inputMode="tel" placeholder="(71) 99999-9999" value={form.telefone}
            onChange={e => campo('telefone', aplicarMascaraTelefone(e.target.value))} />
          <label className={styles.check} htmlFor="n-tel-wa" style={{ marginTop: 6 }}>
            <input id="n-tel-wa" type="checkbox" checked={form.telefoneWhatsapp && !!form.telefone} disabled={!form.telefone}
              onChange={e => campo('telefoneWhatsapp', e.target.checked)} />
            <span>Este telefone é WhatsApp <small>(só quem marca recebe avisos por WhatsApp)</small></span>
          </label>
        </div>
        {!soAssociacao && <>
        <div className={styles.field}>
          <label htmlFor="n-alt">Altura (cm)</label>
          <input id="n-alt" className={styles.input} inputMode="numeric" value={form.alturaCm}
            onChange={e => campo('alturaCm', e.target.value.replace(/\D/g, '').slice(0, 3))} />
        </div>
        <div className={styles.field}>
          <label htmlFor="n-peso">Peso (kg)</label>
          <input id="n-peso" className={styles.input} inputMode="numeric" value={form.pesoKg}
            onChange={e => campo('pesoKg', e.target.value.replace(/\D/g, '').slice(0, 3))} />
        </div>
        <div className={styles.field}>
          <label htmlFor="n-pos">Posição</label>
          <select id="n-pos" className={styles.select} value={form.posicao} onChange={e => campo('posicao', e.target.value)}>
            <option value="">—</option>
            {POSICOES.map(p => <option key={p} value={p}>{p}</option>)}
          </select>
        </div>
        <div className={styles.field}>
          <label className={styles.check} htmlFor="n-plano" style={{ marginTop: 22 }}>
            <input id="n-plano" type="checkbox" checked={form.possuiPlano} onChange={e => campo('possuiPlano', e.target.checked)} />
            Possui plano de saúde
          </label>
        </div>
        {form.possuiPlano && (
          <div className={`${styles.field} ${styles.cheio}`}>
            <label htmlFor="n-nplano">Nome do plano</label>
            <input id="n-nplano" className={styles.input} value={form.nomePlano} onChange={e => campo('nomePlano', e.target.value)} />
          </div>
        )}
        </>}
      </div>

      {!soAssociacao && <fieldset className={styles.fieldset}>
        <legend className={styles.legenda}>Categorias pretendidas</legend>
        {categorias.map(c => (
          <label key={c.id} className={styles.catOpt}>
            <input type="checkbox" checked={selecionadas.includes(c.id)} onChange={() => alternar(c.id)} />
            <span>
              {c.nome}{' '}
              <span className={styles.catMeta}>
                · {c.idadeMinima > 0 ? `${c.idadeMinima}+` : 'qualquer idade'} · {c.sexo ?? 'mista'}
              </span>
            </span>
            <span className={styles.catValor}>{c.valor == null ? 'a definir' : formatarMoeda(c.valor)}</span>
          </label>
        ))}
        <p className={styles.dica}>Só aparecem categorias vinculadas a esta temporada. O valor final é cobrado depois do fim das inscrições, com desconto para quem joga mais de uma.</p>
        {avisos.length > 0 && (
          <div className={styles.aviso}>
            Fora do esperado: {avisos.join('; ')}. A diretoria decidirá se aprova como exceção (a justificativa é dela).
          </div>
        )}
      </fieldset>}

      {comIndicacao && !soAssociacao && (
        <div className={styles.field}>
          <label htmlFor="n-indicou">Quem indicou <span className={styles.dica}>(opcional)</span></label>
          <input id="n-indicou" className={styles.input} maxLength={150} value={form.indicadoPor} onChange={e => campo('indicadoPor', e.target.value)} placeholder="Nome de quem indicou" />
          <span className={styles.dica}>Depois, na lista de inscrições, vincule este nome à ficha de quem indicou (Ações → Indicação).</span>
        </div>
      )}

      <details style={{ margin: '12px 0' }}>
        <summary style={{ cursor: 'pointer', fontWeight: 600 }}>Dados complementares <span className={styles.dica}>(opcional: RG, Instagram, endereço, saúde e emergência)</span></summary>
        <CamposComplementares valor={complementares} onChange={setComplementares} comBasquete={!soAssociacao} prefixo="n" />
        <p className={styles.dica}>Se a pessoa já tem cadastro (mesmo CPF), só entra o que ainda não estava preenchido; para corrigir o que já existe, use “Corrigir dados” na ficha.</p>
      </details>

      <label className={styles.check}>
        <input type="checkbox" checked={form.lgpd} onChange={e => campo('lgpd', e.target.checked)} />
        <span>Declaro que li e consinto com o tratamento dos dados pessoais conforme a LGPD (o instante do aceite é registrado).</span>
      </label>
    </Modal>
  );
}
