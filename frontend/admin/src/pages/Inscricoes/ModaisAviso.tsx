import { useEffect, useState } from 'react';
import {
  type AvisoMontado, type Ficha, ROTULOS_AVISO, type TipoDeAviso, enviarAvisoPorEmail, montarAviso, registrarAvisoPorWhatsapp,
} from '../../api/inscricoes';
import Modal from './Modal';
import styles from './Inscricoes.module.css';

// ---- Link de pagamento (individual, da ficha)

export function ModalLinkDePagamento({ ficha, onConfirmar, onFechar }: {
  ficha: Ficha; onConfirmar: (link: string) => Promise<void>; onFechar: () => void;
}) {
  const [link, setLink] = useState(ficha.linkDePagamento ?? '');
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  async function salvar(valor: string) {
    setSalvando(true);
    setErro('');
    try { await onConfirmar(valor.trim()); } catch (e) { setErro(e instanceof Error ? e.message : 'Erro ao salvar.'); } finally { setSalvando(false); }
  }

  return (
    <Modal titulo={`Link de pagamento — ${ficha.pessoa.nome}`} erro={erro} salvando={salvando} onConfirmar={() => salvar(link)} onFechar={onFechar}>
      <div className={styles.field}>
        <label htmlFor="link-pg">Link atual <small>(só https:// · até 500 caracteres)</small></label>
        <input id="link-pg" className={styles.input} maxLength={500} placeholder="https://" value={link} onChange={e => { setLink(e.target.value); setErro(''); }} />
      </div>
      <p className={styles.modalTexto}>
        Vale para todas as mensagens desta ficha até ser trocado (ex.: ao cobrar o saldo, cole o novo). Cada troca fica na auditoria.
      </p>
      {ficha.linkDePagamento && (
        <button type="button" className={styles.btnSecondary} disabled={salvando} onClick={() => salvar('')}>Remover link</button>
      )}
    </Modal>
  );
}

// ---- Avisar por WhatsApp (pré-visualização antes de abrir o wa.me) e reenvio por e-mail

const TIPOS: TipoDeAviso[] = ['InscricaoRecebida', 'Aprovacao', 'LembreteDeTaxa', 'Cobranca', 'TaxaConfirmada', 'Recusa'];

export function ModalAviso({ ficha, canal, tipoInicial = 'Aprovacao', onFechar, onConcluido }: {
  ficha: Ficha; canal: 'whatsapp' | 'email'; tipoInicial?: TipoDeAviso; onFechar: () => void; onConcluido: (texto: string) => void;
}) {
  const [tipo, setTipo] = useState<TipoDeAviso>(tipoInicial);
  const [aviso, setAviso] = useState<AvisoMontado | null>(null);
  const [erro, setErro] = useState('');
  const [salvando, setSalvando] = useState(false);

  useEffect(() => {
    let ativo = true;
    setAviso(null);
    setErro('');
    montarAviso(ficha.id, tipo)
      .then(a => { if (ativo) setAviso(a); })
      .catch(e => { if (ativo) setErro(e instanceof Error ? e.message : 'Não foi possível montar o aviso.'); });
    return () => { ativo = false; };
  }, [ficha.id, tipo]);

  async function confirmar() {
    if (!aviso) return;
    setSalvando(true);
    setErro('');
    try {
      if (canal === 'whatsapp') {
        if (!aviso.urlWhatsapp) { setErro(aviso.telefoneWhatsapp ? 'A ficha não tem um telefone válido (DDD + número).' : 'O telefone desta pessoa não está marcado como WhatsApp.'); return; }
        window.open(aviso.urlWhatsapp, '_blank', 'noopener');
        await registrarAvisoPorWhatsapp(ficha.id, tipo);
        onConcluido(`WhatsApp aberto para ${ficha.pessoa.nome}: confira e envie a mensagem.`);
      } else {
        await enviarAvisoPorEmail(ficha.id, tipo);
        onConcluido(`E-mail enviado para ${aviso.email}.`);
      }
    } catch (e) {
      setErro(e instanceof Error ? e.message : 'Erro ao enviar.');
    } finally {
      setSalvando(false);
    }
  }

  const whatsapp = canal === 'whatsapp';
  return (
    <Modal titulo={`${whatsapp ? 'Avisar por WhatsApp' : 'Enviar aviso por e-mail'} — ${ficha.pessoa.nome}`} largo erro={erro} salvando={salvando}
      rotuloConfirmar={whatsapp ? 'Abrir no WhatsApp' : 'Enviar e-mail'} onConfirmar={confirmar} onFechar={onFechar}>
      <div className={styles.field}>
        <label htmlFor="aviso-tipo">Mensagem</label>
        <select id="aviso-tipo" className={styles.input} value={tipo} onChange={e => setTipo(e.target.value as TipoDeAviso)}>
          {TIPOS.map(t => <option key={t} value={t}>{ROTULOS_AVISO[t]}</option>)}
        </select>
      </div>
      <p className={styles.modalTexto}>
        {whatsapp ? <>Para: {aviso?.telefone ?? ficha.pessoa.telefone ?? 'sem telefone na ficha'}</> : <>Para: {ficha.pessoa.email}</>}
      </p>
      {aviso && (
        <>
          {!whatsapp && <p className={styles.modalTexto}><b>Assunto:</b> {aviso.assunto}</p>}
          <pre data-testid="aviso-texto" style={{ whiteSpace: 'pre-wrap', fontFamily: 'inherit', background: 'rgba(0,0,0,.04)', padding: 10, borderRadius: 8, maxHeight: 280, overflow: 'auto' }}>
            {`Olá, ${ficha.pessoa.nome.split(' ')[0]}!\n\n${aviso.texto}`}
          </pre>
          <p className={styles.modalTexto}>
            {whatsapp
              ? 'O texto é o mesmo do e-mail. Você confere e envia pelo WhatsApp; o sistema registra na auditoria que o aviso foi aberto.'
              : 'Vai mesmo que a ficha tenha sido feita pela diretoria. O envio fica registrado na auditoria.'}
          </p>
          {whatsapp && !aviso.urlWhatsapp && <div className={styles.aviso}>{aviso.telefoneWhatsapp ? 'Esta ficha não tem um telefone válido (DDD + número).' : 'O telefone desta pessoa não está marcado como WhatsApp: corrija os dados da ficha para avisar por aqui.'}</div>}
        </>
      )}
    </Modal>
  );
}
