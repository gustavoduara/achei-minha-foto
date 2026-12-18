import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { Pedido } from '../../../core/api/modelos';
import { INTERVALO_DA_CONSULTA_MS, PaginaDoPedido } from './pagina-do-pedido';

registerLocaleData(localePt);

const ID = 'ped-1';
const TOKEN = 'ped1.segredo';
const URL_PEDIDO = `/api/publico/pedidos/${ID}`;

const aguardando: Pedido = {
  id: ID,
  status: 'AguardandoPagamento',
  eventoNome: 'Corrida das Araucárias',
  total: 25,
  expiraEm: '2026-12-15T12:30:00Z',
  pixCopiaECola: 'PIX-SIMULADO-123',
  simulado: true,
  pagoEm: null,
  validadeDosLinks: null,
  itens: [
    { fotoId: 'f1', preco: 12.5, urlMiniatura: 'http://fotos.test/m1.jpg', urlDownload: null },
    { fotoId: 'f2', preco: 12.5, urlMiniatura: 'http://fotos.test/m2.jpg', urlDownload: null },
  ],
};

const pago: Pedido = {
  ...aguardando,
  status: 'Pago',
  pixCopiaECola: null,
  pagoEm: '2026-12-15T12:05:00Z',
  validadeDosLinks: '2026-12-15T12:15:00Z',
  itens: aguardando.itens.map((i) => ({
    ...i,
    urlDownload: `http://fotos.test/o-${i.fotoId}.jpg`,
  })),
};

describe('página do pedido', () => {
  let servidor: HttpTestingController;

  function configurar(fragmento: string | null) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
        { provide: INTERVALO_DA_CONSULTA_MS, useValue: 20 },
        { provide: ActivatedRoute, useValue: { snapshot: { fragment: fragmento } } },
      ],
    });
    servidor = TestBed.inject(HttpTestingController);
  }

  async function abrir(resposta: Pedido | null = aguardando, status = 200) {
    const tela = TestBed.createComponent(PaginaDoPedido);
    tela.componentRef.setInput('id', ID);
    await tela.whenStable();
    const pedido = servidor.expectOne(URL_PEDIDO);
    expect(pedido.request.headers.get('X-Pedido')).toBe(TOKEN);
    if (resposta && status === 200) {
      pedido.flush(resposta);
    } else {
      pedido.flush({ title: 'x' }, { status, statusText: 'x' });
    }
    await tela.whenStable();
    const html = tela.nativeElement as HTMLElement;
    const botao = (texto: string) =>
      Array.from(html.querySelectorAll('button')).find((b) => b.textContent!.includes(texto));
    return { tela, html, botao };
  }

  beforeEach(() => {
    vi.stubGlobal('navigator', { clipboard: { writeText: vi.fn().mockResolvedValue(undefined) } });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    servidor.match(() => true);
    servidor.verify();
  });

  it('sem o token no endereço nem chama a api', async () => {
    configurar(null);
    const tela = TestBed.createComponent(PaginaDoPedido);
    tela.componentRef.setInput('id', ID);
    await tela.whenStable();

    servidor.expectNone(URL_PEDIDO);
    expect((tela.nativeElement as HTMLElement).textContent).toContain('Pedido não encontrado');
  });

  it('token recusado mostra o mesmo aviso, sem dizer o motivo', async () => {
    configurar(TOKEN);

    const { html } = await abrir(null, 403);

    expect(html.textContent).toContain('Pedido não encontrado');
  });

  it('mostra o Pix copia e cola, o total e o botão de simular só no provedor simulado', async () => {
    configurar(TOKEN);

    const { html, botao } = await abrir();

    expect(html.textContent!.replace(/\u00a0/g, ' ')).toContain('R$ 25,00');
    expect(html.querySelector<HTMLTextAreaElement>('textarea')!.value).toBe('PIX-SIMULADO-123');
    expect(botao('Simular pagamento')).toBeDefined();
    expect(html.querySelector('a[download]')).toBeNull();
  });

  it('com provedor de verdade não oferece simular', async () => {
    configurar(TOKEN);

    const { botao } = await abrir({ ...aguardando, simulado: false });

    expect(botao('Simular pagamento')).toBeUndefined();
  });

  it('copiar leva o código para a área de transferência', async () => {
    configurar(TOKEN);
    const { tela, html, botao } = await abrir();

    botao('Copiar código')!.click();
    await tela.whenStable();

    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('PIX-SIMULADO-123');
    expect(html.textContent).toContain('Copiado!');
  });

  it('simular chama a api com o token e passa a mostrar os downloads', async () => {
    configurar(TOKEN);
    const { tela, html, botao } = await abrir();

    botao('Simular pagamento')!.click();
    const pedido = servidor.expectOne(`${URL_PEDIDO}/simulacao`);
    expect(pedido.request.headers.get('X-Pedido')).toBe(TOKEN);
    pedido.flush(pago);
    await tela.whenStable();

    expect(html.textContent).toContain('Pagamento confirmado');
    expect(html.querySelectorAll('a[download]')).toHaveLength(2);
    expect(html.querySelector('textarea')).toBeNull();
    expect(html.textContent).toContain('Guarde o endereço');
  });

  /** Espera até a tela fazer a próxima pergunta; o intervalo é curto nos testes. */
  async function esperarPedido(url = URL_PEDIDO) {
    const fim = Date.now() + 2000;
    while (Date.now() < fim) {
      const abertos = servidor.match(url);
      if (abertos.length > 0) {
        return abertos[abertos.length - 1];
      }
      await new Promise((resolver) => setTimeout(resolver, 5));
    }
    throw new Error(`a tela não consultou ${url}`);
  }

  it('consulta de tempos em tempos até o pagamento chegar e para de perguntar', async () => {
    configurar(TOKEN);
    const { tela, html } = await abrir();

    (await esperarPedido()).flush(pago);
    await tela.whenStable();
    expect(html.textContent).toContain('Pagamento confirmado');

    await new Promise((resolver) => setTimeout(resolver, 120));
    expect(servidor.match(URL_PEDIDO)).toHaveLength(0);
    expect(servidor.match(`${URL_PEDIDO}/conferencia`)).toHaveLength(0);
  });

  it('de vez em quando pede ao provedor que confira, caso o aviso não tenha chegado', async () => {
    configurar(TOKEN);
    await abrir();

    const fim = Date.now() + 3000;
    let conferencia: ReturnType<typeof servidor.match> = [];
    while (conferencia.length === 0 && Date.now() < fim) {
      servidor.match(URL_PEDIDO).forEach((p) => p.flush(aguardando));
      conferencia = servidor.match(`${URL_PEDIDO}/conferencia`);
      await new Promise((resolver) => setTimeout(resolver, 5));
    }

    expect(conferencia.length).toBeGreaterThan(0);
    expect(conferencia[0].request.method).toBe('POST');
    expect(conferencia[0].request.headers.get('X-Pedido')).toBe(TOKEN);
    conferencia.forEach((p) => p.flush(aguardando));
  });

  it('falha de rede durante a espera não derruba a tela', async () => {
    configurar(TOKEN);
    const { tela, html } = await abrir();

    (await esperarPedido()).error(new ProgressEvent('error'));
    await tela.whenStable();

    expect(html.querySelector('textarea')).not.toBeNull();
    expect(html.querySelector('[role=alert]')).toBeNull();
  });

  it('erro de servidor ao abrir mostra o aviso e deixa tentar de novo, sem dizer que o pedido não existe', async () => {
    configurar(TOKEN);
    const { tela, html, botao } = await abrir(null, 500);

    expect(html.querySelector('[role=alert]')).not.toBeNull();
    expect(html.textContent).not.toContain('Pedido não encontrado');
    expect(html.querySelector('mat-progress-bar')).toBeNull();

    const tentar = html.querySelector<HTMLButtonElement>('[role=alert] button') ?? botao('Tentar');
    expect(tentar).toBeTruthy();
    tentar!.click();
    servidor.expectOne(URL_PEDIDO).flush(aguardando);
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')).toBeNull();
    expect(html.querySelector('textarea')).not.toBeNull();
  });

  it('simular com erro mostra o motivo e mantém o Pix na tela', async () => {
    configurar(TOKEN);
    const { tela, html, botao } = await abrir();

    botao('Simular pagamento')!.click();
    servidor
      .expectOne(`${URL_PEDIDO}/simulacao`)
      .flush({ title: 'Não foi possível simular.' }, { status: 503, statusText: 'x' });
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')).not.toBeNull();
    expect(html.querySelector('textarea')).not.toBeNull();
    expect(botao('Simular pagamento')!.disabled).toBe(false);
  });

  it('se a área de transferência recusar, orienta a copiar à mão', async () => {
    configurar(TOKEN);
    vi.stubGlobal('navigator', {
      clipboard: { writeText: vi.fn().mockRejectedValue(new Error('negado')) },
    });
    const { tela, html, botao } = await abrir();

    botao('Copiar código')!.click();
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')!.textContent).toContain('copie manualmente');
    expect(html.textContent).not.toContain('Copiado!');
  });

  it('uma consulta lenta não faz outra começar por cima', async () => {
    configurar(TOKEN);
    await abrir();

    const lenta = await esperarPedido();
    await new Promise((resolver) => setTimeout(resolver, 120));
    // com a primeira ainda sem resposta, nenhuma nova foi aberta
    expect(servidor.match(URL_PEDIDO)).toHaveLength(0);
    lenta.flush(aguardando);
  });

  it('pedido cancelado explica e não mostra o Pix', async () => {
    configurar(TOKEN);

    const { html } = await abrir({ ...aguardando, status: 'Cancelado', pixCopiaECola: null });

    expect(html.textContent).toContain('Pedido cancelado');
    expect(html.querySelector('textarea')).toBeNull();
  });

  it('gerar links novos consulta de novo o pedido pago', async () => {
    configurar(TOKEN);
    const { tela, botao } = await abrir(pago);

    botao('Gerar links novos')!.click();
    servidor.expectOne(URL_PEDIDO).flush(pago);
    await tela.whenStable();
  });
});
