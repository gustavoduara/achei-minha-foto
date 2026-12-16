import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID, Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Evento } from '../../core/api/modelos';
import { FormularioDeEvento } from './formulario-de-evento';
import { ListaDeEventos } from './lista-de-eventos';

registerLocaleData(localePt);

export const EVENTO: Evento = {
  id: 'e1',
  nome: 'Corrida das Araucárias',
  data: '2026-11-20',
  precoPorFoto: 12.5,
  local: 'Lages',
  descricao: null,
  diasRetencao: 30,
  codigoAcesso: 'ABCD2345',
  status: 'Rascunho',
  criadoEm: '2026-11-01T10:00:00Z',
};

describe('eventos', () => {
  let servidor: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    servidor = TestBed.inject(HttpTestingController);
  });

  afterEach(() => servidor.verify());

  async function abrir<T>(componente: Type<T>, entradas: Record<string, unknown> = {}) {
    const tela = TestBed.createComponent(componente);
    for (const [nome, valor] of Object.entries(entradas)) {
      tela.componentRef.setInput(nome, valor);
    }
    await tela.whenStable();
    return { tela, html: tela.nativeElement as HTMLElement };
  }

  function digitar(html: HTMLElement, campo: string, valor: string) {
    const entrada = html.querySelector<HTMLInputElement>(`[formControlName="${campo}"]`)!;
    entrada.value = valor;
    entrada.dispatchEvent(new Event('input'));
  }

  it('lista os eventos com data e preço em português', async () => {
    const { tela, html } = await abrir(ListaDeEventos);

    servidor
      .expectOne('/api/eventos?pagina=1&tamanho=12')
      .flush({ itens: [EVENTO], numero: 1, tamanho: 12, total: 1 });
    await tela.whenStable();

    expect(html.textContent).toContain('Corrida das Araucárias');
    expect(html.textContent).toContain('20 de novembro de 2026');
    expect(html.textContent).toContain('12,50');
    expect(html.querySelector('mat-paginator')).toBeNull();
  });

  it('avisa quando a lista falha e permite tentar de novo', async () => {
    const { tela, html } = await abrir(ListaDeEventos);

    servidor
      .expectOne('/api/eventos?pagina=1&tamanho=12')
      .flush(null, { status: 500, statusText: 'x' });
    await tela.whenStable();
    html.querySelector<HTMLButtonElement>('button')!.click();

    servidor
      .expectOne('/api/eventos?pagina=1&tamanho=12')
      .flush({ itens: [], numero: 1, tamanho: 12, total: 0 });
    await tela.whenStable();

    expect(html.textContent).toContain('Nenhum evento');
  });

  it('cria o evento, mandando campos vazios como nulos', async () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { tela, html } = await abrir(FormularioDeEvento);

    digitar(html, 'nome', '  Festa do Pinhão  ');
    digitar(html, 'data', '2027-06-01');
    digitar(html, 'precoPorFoto', '9.9');
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await tela.whenStable();

    const pedido = servidor.expectOne('/api/eventos');
    expect(pedido.request.method).toBe('POST');
    expect(pedido.request.body).toEqual({
      nome: 'Festa do Pinhão',
      data: '2027-06-01',
      precoPorFoto: 9.9,
      local: null,
      descricao: null,
      diasRetencao: 30,
    });
    pedido.flush({ ...EVENTO, id: 'novo' });
    expect(navegar).toHaveBeenCalledWith(['/eventos', 'novo']);
  });

  it('não envia formulário incompleto', async () => {
    const { html } = await abrir(FormularioDeEvento);

    html.querySelector('form')!.dispatchEvent(new Event('submit'));

    servidor.expectNone('/api/eventos');
  });

  it('carrega o evento ao editar e salva com PUT', async () => {
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const { tela, html } = await abrir(FormularioDeEvento, { id: 'e1' });

    servidor.expectOne('/api/eventos/e1').flush(EVENTO);
    await tela.whenStable();
    expect(html.querySelector<HTMLInputElement>('[formControlName="nome"]')!.value).toBe(
      EVENTO.nome,
    );

    html.querySelector('form')!.dispatchEvent(new Event('submit'));

    expect(servidor.expectOne('/api/eventos/e1').request.method).toBe('PUT');
  });

  it('não deixa salvar se o evento não carregou', async () => {
    const { tela, html } = await abrir(FormularioDeEvento, { id: 'e1' });

    servidor.expectOne('/api/eventos/e1').flush(null, { status: 404, statusText: 'x' });
    await tela.whenStable();

    expect(html.querySelector<HTMLButtonElement>('button[type=submit]')!.disabled).toBe(true);
  });
});
