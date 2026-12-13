import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { Foto } from '../../../core/api/modelos';
import { Confirmacao } from '../../../shared/confirmacao';
import { FilaDeEnvio } from '../envio/fila-de-envio';
import { CRIAR_CONEXAO } from '../progresso/conexao';
import { ConexaoFalsa } from '../progresso/conexao-falsa';
import { FotosDoEvento } from './fotos-do-evento';

const foto: Foto = {
  id: 'f1',
  nomeOriginal: 'largada.jpg',
  status: 'Pendente',
  quantidadeRostos: 0,
  tamanhoBytes: 10,
  criadoEm: '2026-11-20T10:00:00Z',
  urlMiniatura: 'http://fotos.test/m.jpg',
  urlVisualizacao: 'http://fotos.test/v.jpg',
  motivoDaFalha: null,
};

const resumo = (indexadas: number, falharam = 0) => ({
  eventoId: 'e1',
  total: 1,
  pendentes: 1 - indexadas - falharam,
  processando: 0,
  indexadas,
  falharam,
});

describe('fotos do evento', () => {
  let conexao: ConexaoFalsa;

  beforeEach(() => {
    conexao = new ConexaoFalsa();
    TestBed.configureTestingModule({
      providers: [
        FilaDeEnvio,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CRIAR_CONEXAO, useValue: () => conexao },
        { provide: Confirmacao, useValue: { perguntar: () => of(true) } },
      ],
    });
  });

  async function abrir() {
    const tela = TestBed.createComponent(FotosDoEvento);
    tela.componentRef.setInput('eventoId', 'e1');
    await tela.whenStable();
    const servidor = TestBed.inject(HttpTestingController);
    const responder = async (atual: Foto, contagem = resumo(0)) => {
      // a abertura e a sincronização da conexão pedem as mesmas coisas
      for (const pedido of servidor.match((r) => r.url === '/api/eventos/e1/fotos')) {
        pedido.flush({ itens: [atual], numero: 1, tamanho: 30, total: 1 });
      }
      for (const pedido of servidor.match('/api/eventos/e1/processamento')) {
        pedido.flush(contagem);
      }
      await tela.whenStable();
    };
    await responder(foto);
    return { tela, servidor, responder, html: tela.nativeElement as HTMLElement };
  }

  it('atualiza a foto e a contagem com o que chega ao vivo', async () => {
    const { tela, html } = await abrir();
    expect(html.textContent).toContain('0 de 1 prontas');

    conexao.receber('ProgressoAtualizado', {
      foto: { eventoId: 'e1', fotoId: 'f1', status: 'Indexada', quantidadeRostos: 3, motivo: null },
      resumo: resumo(1),
    });
    await tela.whenStable();

    expect(html.textContent).toContain('1 de 1 prontas');
    expect(html.textContent).toContain('3 rostos');
  });

  it('reprocessa a foto que falhou', async () => {
    const { html, servidor, responder } = await abrir();
    conexao.simularReconexao();
    await new Promise((resolver) => setTimeout(resolver));
    await responder({ ...foto, status: 'Falhou', motivoDaFalha: 'Imagem ilegível.' }, resumo(0, 1));
    expect(html.textContent).toContain('Imagem ilegível.');

    html.querySelector<HTMLButtonElement>('[aria-label="Reprocessar largada.jpg"]')!.click();

    servidor.expectOne('/api/eventos/e1/fotos/f1/reprocessar').flush({ reenfileiradas: 1 });
  });

  it('exclui depois da confirmação', async () => {
    const { html, servidor } = await abrir();

    html.querySelector<HTMLButtonElement>('[aria-label="Excluir largada.jpg"]')!.click();

    const pedido = servidor.expectOne('/api/eventos/e1/fotos/f1');
    expect(pedido.request.method).toBe('DELETE');
  });
});
