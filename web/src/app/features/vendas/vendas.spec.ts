import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Vendas as VendasResumo } from '../../core/api/modelos';
import { Vendas } from './vendas';

registerLocaleData(localePt);

const resumo: VendasResumo = {
  totais: { pedidos: 2, fotos: 5, receita: 62.5 },
  porEvento: [{ eventoId: 'e1', eventoNome: 'Corrida', pedidos: 2, fotos: 5, receita: 62.5 }],
  pedidos: {
    itens: [
      {
        pedidoId: 'p1',
        eventoNome: 'Corrida',
        pagoEm: '2026-12-15T12:00:00Z',
        fotos: 3,
        total: 37.5,
        comprador: 'a***@exemplo.com',
      },
      {
        pedidoId: 'p2',
        eventoNome: 'Corrida',
        pagoEm: '2026-12-15T11:00:00Z',
        fotos: 2,
        total: 25,
        comprador: 'b***@exemplo.com',
      },
    ],
    numero: 1,
    tamanho: 10,
    total: 2,
  },
};

describe('vendas', () => {
  let servidor: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    servidor = TestBed.inject(HttpTestingController);
  });

  afterEach(() => servidor.verify());

  async function abrir(resposta: VendasResumo | 'erro') {
    const tela = TestBed.createComponent(Vendas);
    await tela.whenStable();
    const pedido = servidor.expectOne((r) => r.url === '/api/vendas');
    expect(pedido.request.params.get('pagina')).toBe('1');
    if (resposta === 'erro') {
      pedido.flush({ title: 'x' }, { status: 500, statusText: 'x' });
    } else {
      pedido.flush(resposta);
    }
    await tela.whenStable();
    return tela.nativeElement as HTMLElement;
  }

  it('mostra totais, vendas por evento e os pedidos com o e-mail mascarado', async () => {
    const html = await abrir(resumo);

    expect(html.querySelector('.totais')!.textContent!.replace(/\u00a0/g, ' ')).toContain(
      'R$ 62,50',
    );
    expect(html.querySelector('.eventos')!.textContent).toContain('5 fotos · 2 pedidos');
    const pedidos = html.querySelectorAll('.pedidos li');
    expect(pedidos).toHaveLength(2);
    expect(pedidos[0].textContent).toContain('a***@exemplo.com');
    expect(html.textContent).not.toContain('ana@');
  });

  it('sem vendas explica que só pedidos pagos entram', async () => {
    const html = await abrir({
      totais: { pedidos: 0, fotos: 0, receita: 0 },
      porEvento: [],
      pedidos: { itens: [], numero: 1, tamanho: 10, total: 0 },
    });

    expect(html.textContent).toContain('Ainda não há vendas');
    expect(html.querySelector('.totais')).toBeNull();
  });

  it('mostra o erro e deixa tentar de novo', async () => {
    const html = await abrir('erro');

    expect(html.querySelector('[role=alert]')).not.toBeNull();
    expect(html.textContent).toContain('Tentar de novo');
  });
});
