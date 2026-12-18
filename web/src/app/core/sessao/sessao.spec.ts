import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Tokens } from '../api/modelos';
import { ArmazenamentoDaSessao } from './armazenamento-da-sessao';
import { Sessao } from './sessao';
import { sessaoInterceptor } from './sessao.interceptor';

const tokens = (sufixo = '1', perfil: Tokens['usuario']['perfil'] = 'Fotografo'): Tokens => ({
  accessToken: `acesso-${sufixo}`,
  refreshToken: `refresh-${sufixo}`,
  expiraEm: '2026-12-13T12:00:00Z',
  usuario: { id: 'u1', nome: 'Ana', email: 'ana@exemplo.test', perfil },
});

/** Deixa as promessas da renovação (trava e http) andarem. */
const assentar = () => new Promise((resolver) => setTimeout(resolver));

describe('sessão', () => {
  let sessao: Sessao;
  let http: HttpClient;
  let servidor: HttpTestingController;
  let armazenamento: ArmazenamentoDaSessao;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([sessaoInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    sessao = TestBed.inject(Sessao);
    http = TestBed.inject(HttpClient);
    servidor = TestBed.inject(HttpTestingController);
    armazenamento = TestBed.inject(ArmazenamentoDaSessao);
  });

  afterEach(() => servidor.verify());

  async function entrar(perfil: Tokens['usuario']['perfil'] = 'Fotografo') {
    const pedido = firstValueFrom(sessao.entrar('ana@exemplo.test', 'senha-bem-longa'));
    servidor.expectOne('/api/auth/login').flush(tokens('1', perfil));
    await pedido;
  }

  it('entra, guarda só o refresh token e expõe o usuário', async () => {
    await entrar();

    expect(sessao.autenticado()).toBe(true);
    expect(sessao.tokenDeAcesso()).toBe('acesso-1');
    expect(armazenamento.ler()).toBe('refresh-1');
    expect(JSON.stringify(localStorage)).not.toContain('acesso-1');
  });

  it('não deixa convidado usar o painel', async () => {
    await entrar('Convidado');

    expect(sessao.autenticado()).toBe(true);
    expect(sessao.podeUsarPainel()).toBe(false);
  });

  it('envia o token só para a própria api', async () => {
    await entrar();

    http.get('/api/eventos').subscribe();
    http.get('https://outro.exemplo.test/api/x').subscribe();

    expect(servidor.expectOne('/api/eventos').request.headers.get('Authorization')).toBe(
      'Bearer acesso-1',
    );
    expect(
      servidor.expectOne('https://outro.exemplo.test/api/x').request.headers.has('Authorization'),
    ).toBe(false);
  });

  it('não manda o token do fotógrafo nas rotas do convidado', async () => {
    await entrar();

    http.get('/api/publico/eventos/ABCD2345').subscribe();

    expect(
      servidor.expectOne('/api/publico/eventos/ABCD2345').request.headers.has('Authorization'),
    ).toBe(false);
  });

  it('com 401 renova uma vez e repete os dois pedidos com o token novo', async () => {
    await entrar();
    const primeiro = firstValueFrom(http.get('/api/a'));
    const segundo = firstValueFrom(http.get('/api/b'));

    servidor.expectOne('/api/a').flush(null, { status: 401, statusText: 'x' });
    servidor.expectOne('/api/b').flush(null, { status: 401, statusText: 'x' });
    await assentar();

    const renovacao = servidor.expectOne('/api/auth/refresh');
    expect(renovacao.request.body).toEqual({ refreshToken: 'refresh-1' });
    renovacao.flush(tokens('2'));
    await assentar();

    for (const url of ['/api/a', '/api/b']) {
      const repetido = servidor.expectOne(url);
      expect(repetido.request.headers.get('Authorization')).toBe('Bearer acesso-2');
      repetido.flush({ ok: true });
    }
    await Promise.all([primeiro, segundo]);
    expect(armazenamento.ler()).toBe('refresh-2');
  });

  it('se a renovação for recusada, encerra e manda para o login', async () => {
    await entrar();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const pedido = firstValueFrom(http.get('/api/a'));

    servidor.expectOne('/api/a').flush(null, { status: 401, statusText: 'x' });
    await assentar();
    servidor.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'x' });

    await expect(pedido).rejects.toMatchObject({ status: 401 });
    expect(sessao.autenticado()).toBe(false);
    expect(armazenamento.ler()).toBeNull();
    expect(navegar).toHaveBeenCalledWith(['/entrar']);
  });

  it('queda de rede na renovação não desloga', async () => {
    await entrar();
    const renovacao = firstValueFrom(sessao.renovar());
    await assentar();

    servidor.expectOne('/api/auth/refresh').error(new ProgressEvent('error'));

    await expect(renovacao).rejects.toBeTruthy();
    expect(sessao.autenticado()).toBe(true);
    expect(armazenamento.ler()).toBe('refresh-1');
  });

  it('restaura a sessão ao abrir quando há refresh token', async () => {
    armazenamento.gravar('refresh-antigo');
    const restauracao = sessao.restaurar();
    await assentar();

    servidor.expectOne('/api/auth/refresh').flush(tokens('9'));
    await restauracao;

    expect(sessao.usuario()?.nome).toBe('Ana');
  });

  it('sem refresh token não chama a api ao abrir', async () => {
    await sessao.restaurar();

    expect(sessao.autenticado()).toBe(false);
  });

  it('sair esquece a sessão e revoga o token na api', async () => {
    await entrar();

    sessao.sair();

    expect(sessao.autenticado()).toBe(false);
    expect(armazenamento.ler()).toBeNull();
    expect(servidor.expectOne('/api/auth/logout').request.body).toEqual({
      refreshToken: 'refresh-1',
    });
  });

  it('se a pessoa sair enquanto a renovação volta, a sessão não reabre', async () => {
    await entrar();
    const renovacao = firstValueFrom(sessao.renovar());
    await assentar();
    const pedido = servidor.expectOne('/api/auth/refresh');

    sessao.sair();
    servidor.expectOne('/api/auth/logout');
    pedido.flush(tokens('2'));
    await renovacao;

    expect(sessao.autenticado()).toBe(false);
    expect(sessao.tokenDeAcesso()).toBeNull();
    expect(armazenamento.ler()).toBeNull();
  });

  it('entrega à conexão em tempo real um token que não está para vencer', async () => {
    const vencido = sessao.entrar('ana@exemplo.test', 'senha-bem-longa').subscribe();
    servidor
      .expectOne('/api/auth/login')
      .flush({ ...tokens('1'), expiraEm: new Date(Date.now() + 10_000).toISOString() });
    vencido.unsubscribe();

    const pedido = sessao.tokenAtualizado();
    await assentar();
    servidor
      .expectOne('/api/auth/refresh')
      .flush({ ...tokens('2'), expiraEm: new Date(Date.now() + 600_000).toISOString() });

    expect(await pedido).toBe('acesso-2');
    expect(await sessao.tokenAtualizado()).toBe('acesso-2');
  });
});
