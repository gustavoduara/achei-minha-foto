import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  it('não mostra a navegação para quem não entrou', async () => {
    const tela = TestBed.createComponent(App);
    await tela.whenStable();
    const html = tela.nativeElement as HTMLElement;

    expect(html.querySelector('.marca')?.textContent).toContain('Achei Minha Foto');
    expect(html.querySelector('nav')).toBeNull();
  });
});
