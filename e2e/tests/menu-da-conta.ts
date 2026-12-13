import { expect, type Page } from '@playwright/test';

/** Menu da pessoa no cabeçalho do site: "Olá, Fulano ▾" no computador; botão "Menu" no celular (<= 640px). */
async function abrirMenu(page: Page, primeiroNome: string) {
  const largura = page.viewportSize()?.width ?? 1280;
  if (largura <= 640) {
    await page.getByRole('button', { name: /^☰?\s*Menu/ }).click();
    return page.locator('#painel-menu');
  }
  await page.getByRole('button', { name: new RegExp(`Olá, ${primeiroNome}`) }).click();
  return page.locator('#menu-da-pessoa');
}

/** Abre o menu da pessoa e vai ao item (ex.: 'Minhas inscrições', 'Minha conta'). */
export async function irPeloMenu(page: Page, primeiroNome: string, item: string | RegExp) {
  const menu = await abrirMenu(page, primeiroNome);
  await menu.getByRole('link', { name: item }).click();
}

/** Abre o menu da pessoa e sai da conta. */
export async function sairPeloMenu(page: Page, primeiroNome: string) {
  const menu = await abrirMenu(page, primeiroNome);
  await menu.getByRole('button', { name: 'Sair da conta' }).click();
  await expect(page.getByRole('banner').getByRole('link', { name: /Entrar/ }).first()).toBeAttached();
}
