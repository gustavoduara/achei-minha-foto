import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Evento } from '../../../core/api/modelos';
import { Confirmacao } from '../../../shared/confirmacao';
import { CRIAR_CONEXAO } from '../progresso/conexao';
import { ConexaoFalsa } from '../progresso/conexao-falsa';
import { DetalheDoEvento } from './detalhe-do-evento';

registerLocaleData(localePt);

const evento: Evento = {
  id: 'e1',
  nome: 'Corrida',
  data: '2026-11-20',
  precoPorFoto: 10,
  local: null,
  descricao: null,
  diasRetencao: 90,
  codigoAcesso: 'ABCD2345',
  status: 'Rascunho',
  criadoEm: '2026-11-01T10:00:00Z',
};

describe('detalhe do evento', () => {
  const perguntar = vi.fn();

  beforeEach(() => {
    perguntar.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
        { provide: Confirmacao, useValue: { perguntar } },
        { provide: CRIAR_CONEXAO, useValue: () => new ConexaoFalsa() },
      ],
    });
  });

  async function abrir(dados: Evento) {
    const tela = TestBed.createComponent(DetalheDoEvento);
    tela.componentRef.setInput('id', dados.id);
    await tela.whenStable();
    const servidor = TestBed.inject(HttpTestingController);
    servidor.expectOne('/api/eventos/e1').flush(dados);
    await tela.whenStable();
    const html = tela.nativeElement as HTMLElement;
    const botao = (texto: string) =>
      Array.from(html.querySelectorAll('button')).find((b) => b.textContent!.trim() === texto);
    return { tela, html, servidor, botao };
  }

  it('rascunho não mostra link; publicar mostra o link com o código', async () => {
    const { tela, html, servidor, botao } = await abrir(evento);
    expect(html.querySelector('app-compartilhar')).toBeNull();

    botao('Publicar')!.click();
    servidor.expectOne('/api/eventos/e1/publicar').flush({ ...evento, status: 'Publicado' });
    await tela.whenStable();

    expect(html.querySelector('app-compartilhar a')?.textContent).toContain('/e/ABCD2345');
  });

  it('só encerra depois da confirmação', async () => {
    perguntar.mockReturnValue(of(false));
    const { servidor, botao } = await abrir(evento);

    botao('Encerrar')!.click();

    servidor.expectNone('/api/eventos/e1/encerrar');
  });

  it('evento encerrado não oferece ações', async () => {
    const { botao, html } = await abrir({ ...evento, status: 'Encerrado' });

    expect(botao('Encerrar')).toBeUndefined();
    expect(botao('Publicar')).toBeUndefined();
    expect(html.textContent).not.toContain('Editar');
  });
});
