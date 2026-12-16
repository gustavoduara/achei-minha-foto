// Gera as imagens do README com o ambiente no ar: `node e2e/capturas.mjs` (em web/).
// Depois, o GIF: ver o comando no fim da execução. Usa retratos de domínio público (NASA).
import { chromium } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const aqui = dirname(fileURLToPath(import.meta.url));
const retratos = resolve(aqui, '../../ai-service/avaliacao/imagens');
const saida = resolve(aqui, '../../docs/imagens');
const video = resolve(aqui, '../test-results/video');
const base = process.env.E2E_URL ?? 'http://localhost:8088';
const foto = (nome) => resolve(retratos, nome);
const celular = { width: 390, height: 844 };
mkdirSync(saida, { recursive: true });

const navegador = await chromium.launch();
const capturar = (pagina, nome, inteira = false) =>
  pagina.screenshot({
    path: resolve(saida, `${nome}.jpg`),
    type: 'jpeg',
    quality: 80,
    fullPage: inteira,
  });

const painel = await (
  await navegador.newContext({ baseURL: base, viewport: { width: 1100, height: 760 } })
).newPage();
await painel.goto('/criar-conta');
await painel.getByLabel('Nome').fill('Estúdio Demonstração');
await painel.getByLabel('E-mail').fill(`demo-${Date.now()}@exemplo.test`);
await painel.getByLabel('Senha').fill('senha-de-teste-demo');
await painel.getByRole('button', { name: 'Criar conta' }).click();
await painel.getByRole('link', { name: 'Novo evento' }).click();
await painel.getByLabel('Nome do evento').fill('Corrida de Verão');
await painel.getByLabel('Data').fill(new Date().toISOString().slice(0, 10));
await painel.getByLabel('Preço por foto').fill('12.5');
await painel.getByLabel('Local').fill('Lages, SC');
await painel.getByRole('button', { name: 'Salvar' }).click();
await painel
  .locator('#fotos')
  .setInputFiles(['hague-01.jpg', 'hague-02.jpg', 'cassada-01.jpg'].map(foto));
await painel.getByText('3 de 3 prontas').waitFor();
await painel.getByRole('button', { name: 'Publicar' }).click();
const linha = painel.getByText('Código do evento:');
const codigo = (await linha.locator('strong').innerText()).trim();
await painel.waitForTimeout(1000);
await capturar(painel, 'painel-do-evento', true);

const contexto = await navegador.newContext({
  baseURL: base,
  viewport: celular,
  recordVideo: { dir: video, size: celular },
});
const convidado = await contexto.newPage();
const pausa = () => convidado.waitForTimeout(1200);
await convidado.goto(`/e/${codigo}`);
await convidado.getByRole('checkbox', { name: 'Li e aceito o termo' }).check();
await pausa();
await capturar(convidado, 'convidado-termo');
await convidado.getByRole('button', { name: 'Aceitar e continuar' }).click();
await convidado.locator('input[type=file]').setInputFiles(foto('hague-03.jpg'));
await pausa();
await convidado.getByRole('button', { name: 'Buscar minhas fotos' }).click();
await convidado.getByRole('heading', { name: /encontrada/ }).waitFor();
await pausa();
await capturar(convidado, 'convidado-resultado');
await convidado.getByRole('button', { name: 'Marcar todas' }).click();
await convidado.getByRole('button', { name: 'Comprar', exact: true }).click();
await convidado.getByLabel('Seu e-mail').fill('convidado@exemplo.test');
await pausa();
await convidado.getByRole('button', { name: 'Gerar o Pix' }).click();
await convidado.locator('img.qr').waitFor();
await pausa();
await capturar(convidado, 'convidado-pix');
await convidado.getByRole('button', { name: 'Simular pagamento' }).click();
await convidado.getByRole('heading', { name: 'Pagamento confirmado' }).waitFor();
await pausa();
const gravacao = await convidado.video().path();
await contexto.close();

await painel.goto('/vendas');
await painel.getByRole('heading', { name: 'Pedidos pagos' }).waitFor();
await capturar(painel, 'painel-vendas');
await navegador.close();

console.log(
  `ffmpeg -y -i "${gravacao}" -vf "fps=8,scale=300:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=128[p];[b][p]paletteuse" docs/imagens/fluxo-do-convidado.gif`,
);
