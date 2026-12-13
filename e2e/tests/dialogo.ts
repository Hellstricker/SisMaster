import { type Page } from '@playwright/test';

/** Responde ao diálogo de confirmação/pergunta do próprio sistema (no lugar da caixa do navegador): preenche o texto, se houver, e aperta o botão. */
export async function responderDialogo(page: Page, botao: string, texto?: string) {
  const dialogo = page.locator('[data-dialogo]');
  await dialogo.waitFor();
  if (texto !== undefined) await dialogo.getByRole('textbox').fill(texto);
  await dialogo.getByRole('button', { name: botao, exact: true }).click();
  await dialogo.waitFor({ state: 'detached' });
}
