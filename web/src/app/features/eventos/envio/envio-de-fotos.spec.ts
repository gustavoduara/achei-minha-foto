import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EnvioDeFotos } from './envio-de-fotos';
import { FilaDeEnvio } from './fila-de-envio';

describe('EnvioDeFotos', () => {
  const item = (id: number, estado: string, mensagem = '') => ({
    id,
    nome: `foto-${id}.jpg`,
    estado,
    progresso: 40,
    mensagem,
  });

  function montar(itens: ReturnType<typeof item>[], ocupada: boolean) {
    const fila = {
      itens: signal(itens),
      enviadas: signal(itens.filter((i) => i.estado === 'enviada').length),
      comProblema: signal(itens.filter((i) => i.estado === 'falhou').length),
      ocupada: signal(ocupada),
      adicionar: vi.fn(),
      cancelar: vi.fn(),
      cancelarTodas: vi.fn(),
      tentarDeNovo: vi.fn(),
      tentarFalhasDeNovo: vi.fn(),
      limparConcluidas: vi.fn(),
    };
    TestBed.configureTestingModule({ providers: [{ provide: FilaDeEnvio, useValue: fila }] });
    const tela = TestBed.createComponent(EnvioDeFotos);
    tela.detectChanges();
    const elemento = tela.nativeElement as HTMLElement;
    const clicar = (rotulo: string) =>
      Array.from(elemento.querySelectorAll('button'))
        .find((b) => (b.getAttribute('aria-label') ?? b.textContent?.trim()) === rotulo)!
        .click();
    return { fila, elemento, clicar };
  }

  it('mostra o andamento e age sobre cada arquivo', () => {
    const { fila, elemento, clicar } = montar(
      [item(1, 'enviada'), item(2, 'enviando'), item(3, 'falhou', 'Sem conexão.')],
      true,
    );

    expect(elemento.textContent).toContain('1 de 3 enviadas');
    expect(elemento.textContent).toContain('1 com problema');
    expect(elemento.textContent).toContain('Sem conexão.');

    clicar('Cancelar foto-2.jpg');
    clicar('Tentar de novo foto-3.jpg');
    clicar('Tentar as falhas de novo');
    clicar('Cancelar envio');

    expect(fila.cancelar).toHaveBeenCalledWith(2);
    expect(fila.tentarDeNovo).toHaveBeenCalledWith(3);
    expect(fila.tentarFalhasDeNovo).toHaveBeenCalled();
    expect(fila.cancelarTodas).toHaveBeenCalled();
  });

  it('com a fila parada oferece limpar a lista', () => {
    const { fila, clicar } = montar([item(1, 'enviada')], false);

    clicar('Limpar lista');

    expect(fila.limparConcluidas).toHaveBeenCalled();
  });

  it('entrega à fila o que foi escolhido ou arrastado', () => {
    const { fila, elemento } = montar([], false);
    const arquivo = new File(['x'], 'a.jpg', { type: 'image/jpeg' });
    const campo = elemento.querySelector<HTMLInputElement>('input[type=file]')!;
    Object.defineProperty(campo, 'files', { value: [arquivo] });
    const soltar = new Event('drop', { cancelable: true });
    Object.defineProperty(soltar, 'dataTransfer', { value: { files: [arquivo] } });

    campo.dispatchEvent(new Event('change'));
    elemento.querySelector('.area')!.dispatchEvent(soltar);

    expect(fila.adicionar).toHaveBeenNthCalledWith(1, [arquivo]);
    expect(fila.adicionar).toHaveBeenNthCalledWith(2, [arquivo]);
    expect(soltar.defaultPrevented).toBe(true);
  });

  it('avisa antes de fechar a aba só enquanto há envio pela metade', () => {
    const { fila } = montar([item(1, 'enviando')], true);
    const fechar = () => {
      const evento = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(evento);
      return evento.defaultPrevented;
    };

    expect(fechar()).toBe(true);
    fila.ocupada.set(false);
    expect(fechar()).toBe(false);
  });
});
