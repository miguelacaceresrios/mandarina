import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { fileURLToPath } from 'node:url';

const pizza = fileURLToPath(new URL('../src/Mandarina.Web/Demo/pizza.webp', import.meta.url));

// Un error en consola también es un fallo: así se nota si la política de seguridad bloquea algo.
test.beforeEach(({ page }) => {
  page.problems = [];
  page.on('pageerror', (error) => page.problems.push(error.message));
  page.on('console', (message) => message.type() === 'error' && page.problems.push(message.text()));
});

async function openEditor(page) {
  await page.goto('/entrar');
  await page.getByLabel('Correo').fill(process.env.ADMIN_EMAIL);
  await page.getByLabel('Contraseña').fill(process.env.ADMIN_PASSWORD);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await page.goto('/editar/horno-norte');
}
const state = (page) => page.locator('#state');

test('cambiar un precio sobre la página y publicarlo', async ({ page }) => {
  await openEditor(page);
  const price = page.locator('[data-kind="list"] [data-edit$="/items/0/price"]');
  const value = `$ ${20 + Math.floor(Math.random() * 70)}.500`;
  await price.fill(value);
  await expect(state(page)).toHaveText('Guardado');

  const visitor = await page.context().newPage();
  await visitor.goto('/s/horno-norte');
  await expect(visitor.locator('.price').first()).not.toHaveText(value);

  await page.getByRole('button', { name: 'Publicar' }).click();
  await expect(state(page)).toHaveText('Publicado');
  await visitor.reload();
  await expect(visitor.locator('.price').first()).toHaveText(value);
  expect(page.problems).toEqual([]);
});

test('agregar, mover, esconder y deshacer', async ({ page }) => {
  await openEditor(page);
  const names = page.locator('#sections .go');
  const before = await names.allTextContents();

  await page.getByLabel('Agregar una sección').selectOption('text');
  await expect(names).toHaveCount(before.length + 1);
  await page.locator('#sections li').last().getByRole('button', { name: 'Subir' }).click();
  await page.locator('#sections li').nth(1).getByRole('button', { name: 'Esconder' }).click();
  await expect(page.locator('#stage .block').nth(1)).toHaveAttribute('data-hidden', 'si');

  for (let i = 0; i < 3; i++) await page.getByRole('button', { name: 'Deshacer' }).click();
  await expect.poll(() => names.allTextContents()).toEqual(before);
  await expect(page.locator('#stage .block').nth(1)).toHaveAttribute('data-hidden', 'no');
  await expect(state(page)).toHaveText('Guardado');
  expect(page.problems).toEqual([]);
});

test('una foto se achica y queda puesta', async ({ page }) => {
  await openEditor(page);
  const image = page.locator('[data-kind="text"] img');
  const old = await image.getAttribute('src');
  const chooser = page.waitForEvent('filechooser');
  await page.locator('[data-kind="text"]').getByRole('button', { name: 'Cambiar' }).click();
  await (await chooser).setFiles(pizza);
  await expect(image).not.toHaveAttribute('src', old);
  await expect.poll(() => image.evaluate((img) => img.naturalWidth)).toBeGreaterThan(0);
  await page.getByRole('button', { name: 'Deshacer' }).click();
  await expect(image).toHaveAttribute('src', old);
  await expect(state(page)).toHaveText('Guardado');
});

test('si otra pestaña guardó, avisa y no pisa lo suyo', async ({ page }) => {
  await openEditor(page);
  const other = await page.context().newPage();
  await other.goto('/editar/horno-norte');
  const note = '[data-kind="list"] [data-edit$="/note"]';
  await other.locator(note).fill('La cambió la otra pestaña');
  await expect(state(other)).toHaveText('Guardado');

  await page.locator(note).fill('Esto llega tarde');
  await expect(state(page)).toContainText('otra pestaña');
  await other.reload();
  await expect(other.locator(note)).toHaveText('La cambió la otra pestaña');
});

test('el editor cabe y funciona en un celular', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 800 });
  await openEditor(page);
  await page.getByRole('button', { name: 'Opciones' }).click();
  await expect(page.locator('#panel')).toBeVisible();
  await page.locator('#sections .go').nth(1).click();
  await expect(page.locator('#panel')).toBeHidden();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});

for (const path of ['/', '/entrar', '/s/horno-norte', '/editar/horno-norte']) {
  test(`accesibilidad de ${path}`, async ({ page }) => {
    await openEditor(page);
    await page.goto(path);
    expect((await new AxeBuilder({ page }).analyze()).violations.map((v) => `${v.id}: ${v.nodes[0].html}`)).toEqual([]);
  });
}
