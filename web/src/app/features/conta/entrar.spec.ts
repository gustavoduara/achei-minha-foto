import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Entrar } from './entrar';

const tokens = (perfil: string) => ({
  accessToken: 'a',
  refreshToken: 'r',
  expiraEm: '2026-12-13T12:00:00Z',
  usuario: { id: '1', nome: 'Ana', email: 'ana@exemplo.test', perfil },
});

describe('Entrar', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [Entrar],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  async function preencherEEnviar(email: string, senha: string, voltar?: string) {
    const tela = TestBed.createComponent(Entrar);
    if (voltar) {
      tela.componentRef.setInput('voltar', voltar);
    }
    await tela.whenStable();
    const html = tela.nativeElement as HTMLElement;
    const campos = html.querySelectorAll('input');
    for (const [campo, valor] of [
      [campos[0], email],
      [campos[1], senha],
    ] as const) {
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    }
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await tela.whenStable();
    return { tela, html };
  }

  it('não chama a api com o formulário inválido', async () => {
    await preencherEEnviar('nao-e-email', '');

    TestBed.inject(HttpTestingController).expectNone('/api/auth/login');
  });

  it('entra e volta para a página pedida', async () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await preencherEEnviar('ana@exemplo.test', 'senha-bem-longa', '/eventos/42');

    TestBed.inject(HttpTestingController).expectOne('/api/auth/login').flush(tokens('Fotografo'));

    expect(navegar).toHaveBeenCalledWith('/eventos/42');
  });

  it('não redireciona para fora do app', async () => {
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await preencherEEnviar('ana@exemplo.test', 'senha-bem-longa', 'https://malicioso.test');

    TestBed.inject(HttpTestingController).expectOne('/api/auth/login').flush(tokens('Fotografo'));

    expect(navegar).toHaveBeenCalledWith('/eventos');
  });

  it('mostra o motivo quando a api recusa', async () => {
    const { tela, html } = await preencherEEnviar('ana@exemplo.test', 'errada');

    TestBed.inject(HttpTestingController)
      .expectOne('/api/auth/login')
      .flush({ title: 'E-mail ou senha inválidos.' }, { status: 401, statusText: 'x' });
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')?.textContent).toContain('E-mail ou senha inválidos.');
  });

  it('recusa conta de convidado', async () => {
    const { tela, html } = await preencherEEnviar('ana@exemplo.test', 'senha-bem-longa');
    const servidor = TestBed.inject(HttpTestingController);

    servidor.expectOne('/api/auth/login').flush(tokens('Convidado'));
    servidor.expectOne('/api/auth/logout').flush(null);
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')?.textContent).toContain('convidado');
  });
});
