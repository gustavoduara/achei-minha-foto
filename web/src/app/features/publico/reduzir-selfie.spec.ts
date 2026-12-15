import { reduzirSelfie } from './reduzir-selfie';

describe('reduzir selfie', () => {
  it('sem suporte do navegador devolve o arquivo original', async () => {
    const original = new Blob(['x'], { type: 'image/jpeg' });
    vi.stubGlobal('createImageBitmap', () => Promise.reject(new Error('sem suporte')));

    expect(await reduzirSelfie(original)).toBe(original);

    vi.unstubAllGlobals();
  });

  it('redimensiona para caber no lado máximo e devolve jpeg', async () => {
    const fechar = vi.fn();
    const desenhar = vi.fn();
    vi.stubGlobal('createImageBitmap', () =>
      Promise.resolve({ width: 4000, height: 3000, close: fechar }),
    );
    const criar = document.createElement.bind(document);
    vi.spyOn(document, 'createElement').mockImplementation((nome: string) => {
      if (nome !== 'canvas') {
        return criar(nome);
      }
      return {
        width: 0,
        height: 0,
        getContext: () => ({ drawImage: desenhar }),
        toBlob: (resolver: BlobCallback, tipo: string) =>
          resolver(new Blob(['reduzida'], { type: tipo })),
      } as unknown as HTMLCanvasElement;
    });

    const resultado = await reduzirSelfie(new Blob(['x']));

    expect(desenhar).toHaveBeenCalledWith(expect.anything(), 0, 0, 1280, 960);
    expect(resultado.type).toBe('image/jpeg');
    expect(fechar).toHaveBeenCalled();

    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });
});
