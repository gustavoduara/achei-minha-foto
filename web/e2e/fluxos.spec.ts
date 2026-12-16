import { expect, Page, test } from '@playwright/test';
import { existsSync, readFileSync, statSync } from 'node:fs';
import { resolve } from 'node:path';

// retratos em domínio público, fora do git: `python ai-service/avaliacao/baixar_imagens.py`
const imagens = resolve(__dirname, '../../ai-service/avaliacao/imagens');
const fotoDaPessoa = resolve(imagens, 'hague-01.jpg');
const fotoDeOutraPessoa = resolve(imagens, 'cassada-01.jpg');
const selfieDaPessoa = resolve(imagens, 'hague-03.jpg');

const conta = {
  nome: 'Fotógrafa E2E',
  email: `e2e-${Date.now()}@exemplo.test`,
  senha: 'senha-de-teste-e2e',
};
const nomeDoEvento = `Corrida E2E ${Date.now()}`;

test.describe.serial('do envio das fotos à entrega', () => {
  let fotografa: Page;
  let convidado: Page;
  let codigo: string;

  test.beforeAll(async ({ browser }) => {
    for (const arquivo of [fotoDaPessoa, fotoDeOutraPessoa, selfieDaPessoa]) {
      expect(existsSync(arquivo), `falta ${arquivo}: rode baixar_imagens.py`).toBe(true);
    }
    // cada um no seu navegador: o convidado não pode herdar a sessão da fotógrafa
    fotografa = await (await browser.newContext()).newPage();
    convidado = await (
      await browser.newContext({ viewport: { width: 390, height: 844 } })
    ).newPage();
  });

  test.afterAll(async () => {
    await fotografa?.context().close();
    await convidado?.context().close();
  });

  test('o fotógrafo cria a conta, envia as fotos e publica o evento', async () => {
    await fotografa.goto('/criar-conta');
    await fotografa.getByLabel('Nome').fill(conta.nome);
    await fotografa.getByLabel('E-mail').fill(conta.email);
    await fotografa.getByLabel('Senha').fill(conta.senha);
    await fotografa.getByRole('button', { name: 'Criar conta' }).click();

    await fotografa.getByRole('link', { name: 'Novo evento' }).click();
    await fotografa.getByLabel('Nome do evento').fill(nomeDoEvento);
    await fotografa.getByLabel('Data').fill(new Date().toISOString().slice(0, 10));
    await fotografa.getByLabel('Preço por foto').fill('12.5');
    await fotografa.getByRole('button', { name: 'Salvar' }).click();
    await expect(fotografa.getByRole('heading', { name: nomeDoEvento })).toBeVisible();

    await fotografa.locator('#fotos').setInputFiles([fotoDaPessoa, fotoDeOutraPessoa]);
    // o andamento chega ao vivo, pela fila e pela IA
    await expect(fotografa.getByText('2 de 2 prontas')).toBeVisible();

    await fotografa.getByRole('button', { name: 'Publicar' }).click();
    const linha = fotografa.getByText('Código do evento:');
    await expect(linha).toBeVisible();
    codigo = (await linha.locator('strong').innerText()).trim();
  });

  test('o convidado aceita o termo e acha só as fotos dele com uma selfie', async () => {
    await convidado.goto(`/e/${codigo}`);
    await expect(convidado.getByRole('heading', { name: nomeDoEvento })).toBeVisible();
    await convidado.getByRole('checkbox', { name: 'Li e aceito o termo' }).check();
    await convidado.getByRole('button', { name: 'Aceitar e continuar' }).click();

    await convidado.locator('input[type=file]').setInputFiles(selfieDaPessoa);
    await convidado.getByRole('button', { name: 'Buscar minhas fotos' }).click();

    await expect(convidado.getByRole('heading', { name: '1 foto encontrada' })).toBeVisible();
  });

  test('o convidado paga por Pix, baixa o original e a venda aparece para o fotógrafo', async () => {
    await convidado.getByRole('checkbox', { name: 'Comprar a foto 1' }).check();
    await convidado.getByRole('button', { name: 'Comprar', exact: true }).click();
    await convidado.getByLabel('Seu e-mail').fill('convidado@exemplo.test');
    await convidado.getByRole('button', { name: 'Gerar o Pix' }).click();

    await expect(convidado.getByRole('heading', { name: 'Pague com Pix' })).toBeVisible();
    await expect(convidado.getByLabel('Pix copia e cola')).not.toHaveValue('');
    await convidado.getByRole('button', { name: 'Simular pagamento' }).click();
    await expect(convidado.getByRole('heading', { name: 'Pagamento confirmado' })).toBeVisible();

    const [baixado] = await Promise.all([
      convidado.waitForEvent('download'),
      convidado.getByRole('link', { name: 'Baixar' }).click(),
    ]);
    // o que se compra é o arquivo original, sem marca d'água
    const entregue = readFileSync(await baixado.path());
    expect(entregue.length).toBe(statSync(fotoDaPessoa).size);

    await fotografa.goto('/vendas');
    await expect(fotografa.getByRole('heading', { name: 'Pedidos pagos' })).toBeVisible();
    await expect(fotografa.getByText('c***@exemplo.test')).toBeVisible();
    await expect(fotografa.getByText(nomeDoEvento).first()).toBeVisible();
  });
});
