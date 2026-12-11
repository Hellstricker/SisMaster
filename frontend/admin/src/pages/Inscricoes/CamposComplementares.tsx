import { useRef, useState } from 'react';
import { obter } from '../../api/http';
import type { ComplementaresDaFicha, DadosComplementares } from '../../api/inscricoes';
import { aplicarMascaraCep, aplicarMascaraTelefone } from '../../utils/formatacao';
import styles from './Inscricoes.module.css';

/** Os campos como o formulário os guarda (texto, já com máscara onde há). */
export interface ComplementaresForm {
  rg: string; instagram: string; cep: string; logradouro: string; numero: string; complemento: string; bairro: string; cidade: string; uf: string;
  tipoSanguineo: string; contatoNome: string; contatoTelefone: string; ultimoAno: string;
}

export const COMPLEMENTARES_VAZIOS: ComplementaresForm = {
  rg: '', instagram: '', cep: '', logradouro: '', numero: '', complemento: '', bairro: '', cidade: '', uf: '',
  tipoSanguineo: '', contatoNome: '', contatoTelefone: '', ultimoAno: '',
};

const TIPOS_SANGUINEOS: [string, string][] = [
  ['', 'Não informado'], ['A+', 'A+'], ['A-', 'A−'], ['B+', 'B+'], ['B-', 'B−'], ['AB+', 'AB+'], ['AB-', 'AB−'], ['O+', 'O+'], ['O-', 'O−'], ['NaoSei', 'Não sei'],
];

const UFS = ['AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO'];

export function complementaresDeApi(d: ComplementaresDaFicha): ComplementaresForm {
  const c = d.complementares;
  return {
    rg: c.rg ?? '', instagram: c.instagram ? `@${c.instagram}` : '', cep: aplicarMascaraCep(c.cep ?? ''), logradouro: c.logradouro ?? '', numero: c.numero ?? '',
    complemento: c.complemento ?? '', bairro: c.bairro ?? '', cidade: c.cidade ?? '', uf: c.uf ?? '', tipoSanguineo: c.tipoSanguineo ?? '',
    contatoNome: c.contatoEmergenciaNome ?? '', contatoTelefone: aplicarMascaraTelefone(c.contatoEmergenciaTelefone ?? ''),
    ultimoAno: d.ultimoAnoBasquete?.toString() ?? '',
  };
}

const texto = (v: string) => v.trim() || null;

/** Para a correção da ficha: o que vai vazio apaga. */
export function complementaresParaApi(f: ComplementaresForm): ComplementaresDaFicha {
  return {
    complementares: {
      rg: texto(f.rg), instagram: texto(f.instagram.replace(/^@/, '')), cep: f.cep.replace(/\D/g, '') || null, logradouro: texto(f.logradouro), numero: texto(f.numero),
      complemento: texto(f.complemento), bairro: texto(f.bairro), cidade: texto(f.cidade), uf: texto(f.uf), tipoSanguineo: texto(f.tipoSanguineo),
      contatoEmergenciaNome: texto(f.contatoNome), contatoEmergenciaTelefone: f.contatoTelefone.replace(/\D/g, '') || null,
    },
    ultimoAnoBasquete: f.ultimoAno ? Number(f.ultimoAno) : null,
  };
}

/** Para a nova inscrição: só vai o que foi preenchido. */
export function complementaresDaNovaInscricao(f: ComplementaresForm): { complementares?: Partial<DadosComplementares>; ultimoAnoBasquete?: number } {
  const { complementares, ultimoAnoBasquete } = complementaresParaApi(f);
  const preenchidos = Object.fromEntries(Object.entries(complementares).filter(([, v]) => v !== null)) as Partial<DadosComplementares>;
  return {
    complementares: Object.keys(preenchidos).length > 0 ? preenchidos : undefined,
    ultimoAnoBasquete: ultimoAnoBasquete ?? undefined,
  };
}

/** Mensagem do primeiro problema, ou vazio se está tudo certo (o servidor revalida). */
export function validarComplementares(f: ComplementaresForm, comBasquete: boolean): string {
  if (f.cep && f.cep.replace(/\D/g, '').length !== 8) return 'CEP incompleto: são 8 números.';
  if (f.contatoTelefone && ![10, 11].includes(f.contatoTelefone.replace(/\D/g, '').length)) return 'Telefone de emergência incompleto: informe o DDD e o número.';
  if (f.instagram && !/^@?[A-Za-z0-9._]{1,30}$/.test(f.instagram.trim())) return 'Instagram: informe só o usuário, como @usuario.';
  if (comBasquete && f.ultimoAno && (f.ultimoAno.length !== 4 || Number(f.ultimoAno) < 1930 || Number(f.ultimoAno) > new Date().getFullYear()))
    return `Último ano jogando basquete: informe um ano entre 1930 e ${new Date().getFullYear()}.`;
  return '';
}

/** Os blocos "Documento e contato", "Endereço", "Saúde e emergência" e (se for o caso) "Basquete". Tudo opcional. */
export default function CamposComplementares({ valor, onChange, comBasquete = true, prefixo = 'c' }: {
  valor: ComplementaresForm; onChange: (v: ComplementaresForm) => void; comBasquete?: boolean; prefixo?: string;
}) {
  const campo = <K extends keyof ComplementaresForm>(k: K, v: string) => onChange({ ...valor, [k]: v });
  const atual = useRef(valor);
  atual.current = valor;
  const [cepMsg, setCepMsg] = useState('');

  /** Com o CEP completo, busca o endereço e preenche só o que ainda está vazio (o que a pessoa digitou fica). */
  async function mudarCep(texto: string) {
    const mascarado = aplicarMascaraCep(texto);
    campo('cep', mascarado);
    setCepMsg('');
    const digitos = mascarado.replace(/\D/g, '');
    if (digitos.length !== 8) return;
    setCepMsg('Buscando o endereço…');
    try {
      const e = await obter<{ logradouro?: string; bairro?: string; cidade?: string; uf?: string }>(`/api/cep/${digitos}`, 'CEP não encontrado.');
      const v = atual.current;
      onChange({ ...v, logradouro: v.logradouro || e.logradouro || '', bairro: v.bairro || e.bairro || '', cidade: v.cidade || e.cidade || '', uf: v.uf || e.uf || '' });
      setCepMsg('Endereço preenchido pelo CEP: confira e complete o número.');
    } catch {
      setCepMsg('CEP não encontrado: preencha o endereço à mão.');
    }
  }
  const id = (n: string) => `${prefixo}-${n}`;
  return (
    <div data-testid="dados-complementares">
      <fieldset className={styles.fieldset}>
        <legend className={styles.legenda}>Documento e contato <span className={styles.dica}>(opcional)</span></legend>
        <div className={styles.grid}>
          <div className={styles.field}><label htmlFor={id('rg')}>RG</label>
            <input id={id('rg')} className={styles.input} maxLength={20} value={valor.rg} onChange={e => campo('rg', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('insta')}>Instagram</label>
            <input id={id('insta')} className={styles.input} maxLength={31} placeholder="@usuario" value={valor.instagram} onChange={e => campo('instagram', e.target.value)} /></div>
        </div>
      </fieldset>

      <fieldset className={styles.fieldset}>
        <legend className={styles.legenda}>Endereço <span className={styles.dica}>(opcional)</span></legend>
        <div className={styles.grid}>
          <div className={styles.field}><label htmlFor={id('cep')}>CEP</label>
            <input id={id('cep')} className={styles.input} inputMode="numeric" placeholder="00000-000" value={valor.cep} onChange={e => void mudarCep(e.target.value)} />
            {cepMsg && <small className={styles.dica} role="status" data-testid={`${prefixo}-cep-msg`}>{cepMsg}</small>}</div>
          <div className={styles.field}><label htmlFor={id('cidade')}>Cidade</label>
            <input id={id('cidade')} className={styles.input} maxLength={80} value={valor.cidade} onChange={e => campo('cidade', e.target.value)} /></div>
          <div className={`${styles.field} ${styles.cheio}`}><label htmlFor={id('logr')}>Logradouro</label>
            <input id={id('logr')} className={styles.input} maxLength={150} placeholder="Rua, avenida..." value={valor.logradouro} onChange={e => campo('logradouro', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('num')}>Número</label>
            <input id={id('num')} className={styles.input} maxLength={20} value={valor.numero} onChange={e => campo('numero', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('compl')}>Complemento</label>
            <input id={id('compl')} className={styles.input} maxLength={80} placeholder="Apto, bloco" value={valor.complemento} onChange={e => campo('complemento', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('bairro')}>Bairro</label>
            <input id={id('bairro')} className={styles.input} maxLength={80} value={valor.bairro} onChange={e => campo('bairro', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('uf')}>UF</label>
            <select id={id('uf')} className={styles.select} value={valor.uf} onChange={e => campo('uf', e.target.value)}>
              <option value="">—</option>
              {UFS.map(u => <option key={u} value={u}>{u}</option>)}
            </select></div>
        </div>
      </fieldset>

      <fieldset className={styles.fieldset}>
        <legend className={styles.legenda}>Saúde e emergência <span className={styles.dica}>(opcional · só a gestão vê)</span></legend>
        <div className={styles.grid}>
          <div className={styles.field}><label htmlFor={id('sangue')}>Tipo sanguíneo</label>
            <select id={id('sangue')} className={styles.select} value={valor.tipoSanguineo} onChange={e => campo('tipoSanguineo', e.target.value)}>
              {TIPOS_SANGUINEOS.map(([v, r]) => <option key={v} value={v}>{r}</option>)}
            </select></div>
          <div className={styles.field}><label htmlFor={id('emerg-nome')}>Contato em caso de emergência</label>
            <input id={id('emerg-nome')} className={styles.input} maxLength={100} placeholder="Nome (parentesco)" value={valor.contatoNome} onChange={e => campo('contatoNome', e.target.value)} /></div>
          <div className={styles.field}><label htmlFor={id('emerg-tel')}>Telefone de emergência</label>
            <input id={id('emerg-tel')} className={styles.input} inputMode="tel" placeholder="(00) 00000-0000" value={valor.contatoTelefone} onChange={e => campo('contatoTelefone', aplicarMascaraTelefone(e.target.value))} /></div>
        </div>
      </fieldset>

      {comBasquete && (
        <fieldset className={styles.fieldset}>
          <legend className={styles.legenda}>Basquete <span className={styles.dica}>(opcional · desta temporada)</span></legend>
          <div className={styles.field} style={{ maxWidth: 220 }}><label htmlFor={id('ano')}>Último ano em que jogou basquete</label>
            <input id={id('ano')} className={styles.input} inputMode="numeric" maxLength={4} placeholder="AAAA" value={valor.ultimoAno} onChange={e => campo('ultimoAno', e.target.value.replace(/\D/g, '').slice(0, 4))} /></div>
        </fieldset>
      )}
    </div>
  );
}
