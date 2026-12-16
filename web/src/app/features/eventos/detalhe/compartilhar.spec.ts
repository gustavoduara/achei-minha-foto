import { TestBed } from '@angular/core/testing';
import { Compartilhar } from './compartilhar';

describe('Compartilhar', () => {
  async function montar(writeText: (texto: string) => Promise<void>) {
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const tela = TestBed.createComponent(Compartilhar);
    tela.componentRef.setInput('codigo', 'ABCD2345');
    tela.detectChanges();
    const elemento = tela.nativeElement as HTMLElement;
    const copiar = async () => {
      elemento.querySelector('button')!.click();
      await new Promise((resolver) => setTimeout(resolver));
      tela.detectChanges();
    };
    return { tela, elemento, copiar };
  }

  it('mostra o link do convidado, com QR code, e copia', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    const { tela, elemento, copiar } = await montar(writeText);
    const link = `${location.origin}/e/ABCD2345`;

    await vi.waitFor(() => {
      tela.detectChanges();
      expect(elemento.querySelector('img')?.getAttribute('src')).toMatch(/^data:image/);
    });
    await copiar();

    expect(writeText).toHaveBeenCalledWith(link);
    expect(elemento.querySelector('.link a')?.getAttribute('href')).toBe(link);
    expect(elemento.textContent).toContain('Link copiado.');
  });

  it('explica o que fazer quando o navegador não deixa copiar', async () => {
    const { elemento, copiar } = await montar(() => Promise.reject(new Error('negado')));

    await copiar();

    expect(elemento.textContent).toContain('Selecione o link e copie');
  });
});
