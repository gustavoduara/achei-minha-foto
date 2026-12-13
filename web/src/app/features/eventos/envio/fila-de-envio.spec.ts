import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BYTES_POR_ARQUIVO, FilaDeEnvio } from './fila-de-envio';

const foto = (nome: string, tipo = 'image/jpeg', tamanho = 10) =>
  new File([new Uint8Array(tamanho)], nome, { type: tipo });

const URL_DE_ENVIO = '/api/eventos/e1/fotos';

describe('fila de envio', () => {
  let fila: FilaDeEnvio;
  let servidor: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [FilaDeEnvio, provideHttpClient(), provideHttpClientTesting()],
    });
    fila = TestBed.inject(FilaDeEnvio);
    fila.usarEvento('e1');
    servidor = TestBed.inject(HttpTestingController);
  });

  const estados = () => fila.itens().map((item) => item.estado);
  const aceitar = () => ({ aceitas: [{}], recusadas: [] });

  it('recusa o que a api recusaria, sem gastar rede', () => {
    fila.adicionar([
      foto('texto.txt', 'text/plain'),
      foto('gigante.jpg', 'image/jpeg', BYTES_POR_ARQUIVO + 1),
      foto('vazia.jpg', 'image/jpeg', 0),
    ]);

    expect(estados()).toEqual(['recusada', 'recusada', 'recusada']);
    servidor.expectNone(URL_DE_ENVIO);
  });

  it('envia no máximo três por vez, uma foto por requisição', () => {
    fila.adicionar(['1', '2', '3', '4', '5'].map((n) => foto(`${n}.jpg`)));

    const pedidos = servidor.match(URL_DE_ENVIO);
    expect(pedidos).toHaveLength(3);
    expect((pedidos[0].request.body as FormData).getAll('arquivos')).toHaveLength(1);

    pedidos[0].flush(aceitar());
    expect(servidor.match(URL_DE_ENVIO)).toHaveLength(1);
    expect(estados()).toEqual(['enviada', 'enviando', 'enviando', 'enviando', 'na-fila']);
  });

  it('mostra o progresso e avisa quando a foto é aceita', () => {
    const avisos = vi.fn();
    fila.aceitas.subscribe(avisos);
    fila.adicionar([foto('a.jpg')]);
    const pedido = servidor.expectOne(URL_DE_ENVIO);

    pedido.event({ type: HttpEventType.UploadProgress, loaded: 40, total: 80 });
    expect(fila.itens()[0].progresso).toBe(50);

    pedido.flush(aceitar());
    expect(fila.itens()[0].estado).toBe('enviada');
    expect(avisos).toHaveBeenCalledOnce();
    expect(fila.ocupada()).toBe(false);
  });

  it('mostra o motivo quando a api recusa o arquivo', () => {
    fila.adicionar([foto('a.jpg')]);

    servidor
      .expectOne(URL_DE_ENVIO)
      .flush({ aceitas: [], recusadas: [{ nome: 'a.jpg', motivo: 'Foto repetida.' }] });

    expect(fila.itens()[0]).toMatchObject({ estado: 'recusada', mensagem: 'Foto repetida.' });
  });

  it('falha de rede permite tentar de novo', () => {
    fila.adicionar([foto('a.jpg')]);
    servidor.expectOne(URL_DE_ENVIO).error(new ProgressEvent('error'));
    expect(fila.itens()[0].estado).toBe('falhou');

    fila.tentarFalhasDeNovo();
    servidor.expectOne(URL_DE_ENVIO).flush(aceitar());

    expect(fila.itens()[0].estado).toBe('enviada');
  });

  it('cancelar aborta o pedido e libera a vaga', () => {
    fila.adicionar(['1', '2', '3', '4'].map((n) => foto(`${n}.jpg`)));
    const pedidos = servidor.match(URL_DE_ENVIO);

    fila.cancelar(fila.itens()[0].id);

    expect(pedidos[0].cancelled).toBe(true);
    servidor.expectOne(URL_DE_ENVIO);
    expect(estados()[0]).toBe('cancelada');

    fila.cancelarTodas();
    expect(estados()).toEqual(['cancelada', 'cancelada', 'cancelada', 'cancelada']);
    expect(fila.ocupada()).toBe(false);
  });
});
