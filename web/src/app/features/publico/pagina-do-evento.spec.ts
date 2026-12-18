import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { EventoPublico } from '../../core/api/modelos';
import { Confirmacao } from '../../shared/confirmacao';
import { ComprovanteGuardado } from './comprovante-guardado';
import { PaginaDoEvento } from './pagina-do-evento';

registerLocaleData(localePt);

const CODIGO = 'ABCD2345';
const URL_EVENTO = `/api/publico/eventos/${CODIGO}`;

const evento: EventoPublico = {
  nome: 'Corrida das Araucárias',
  data: '2026-11-20',
  local: 'Lages',
  versaoTermo: '1.0',
  finalidade: 'Comparar o seu rosto com os das fotos.',
  excluirRostosEm: '2027-02-18',
  precoPorFoto: 12.5,
};

describe('página do convidado', () => {
  let servidor: HttpTestingController;
  let comprovantes: ComprovanteGuardado;
  const perguntar = vi.fn();
  const navegar = vi.fn();

  beforeEach(() => {
    sessionStorage.clear();
    perguntar.mockReset().mockReturnValue(of(true));
    navegar.mockReset().mockResolvedValue(true);
    // sem canvas no jsdom: a redução cai no arquivo original, que é o que queremos testar aqui
    vi.stubGlobal('createImageBitmap', () => Promise.reject(new Error('sem suporte')));
    // o jsdom não cria URLs de Blob; o que importa é a prévia usar a URL e depois soltá-la
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:previa');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
        { provide: Confirmacao, useValue: { perguntar } },
        { provide: Router, useValue: { navigate: navegar } },
      ],
    });
    servidor = TestBed.inject(HttpTestingController);
    comprovantes = TestBed.inject(ComprovanteGuardado);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    servidor.verify();
  });

  async function abrir(resposta: EventoPublico | null = evento) {
    const tela = TestBed.createComponent(PaginaDoEvento);
    tela.componentRef.setInput('codigo', CODIGO);
    await tela.whenStable();
    const pedido = servidor.expectOne(URL_EVENTO);
    if (resposta) {
      pedido.flush(resposta);
    } else {
      pedido.flush({ title: 'Evento não encontrado.' }, { status: 404, statusText: 'x' });
    }
    await tela.whenStable();
    const html = tela.nativeElement as HTMLElement;
    const botao = (texto: string) =>
      Array.from(html.querySelectorAll('button')).find((b) => b.textContent!.includes(texto));
    const depois = async () => {
      await tela.whenStable();
      await new Promise((resolver) => setTimeout(resolver));
      await tela.whenStable();
    };
    return { tela, html, botao, depois };
  }

  async function escolherSelfie(ctx: Awaited<ReturnType<typeof abrir>>) {
    const campo = ctx.html.querySelector<HTMLInputElement>('input[type=file]')!;
    const arquivo = new File(['rosto'], 'eu.jpg', { type: 'image/jpeg' });
    Object.defineProperty(campo, 'files', { value: [arquivo], configurable: true });
    campo.dispatchEvent(new Event('change'));
    await ctx.depois();
  }

  const busca = (total: number) => ({
    total,
    fotos: Array.from({ length: total }, (_, i) => ({
      id: `f${i}`,
      urlMiniatura: `http://fotos.test/m${i}.jpg`,
      urlVisualizacao: `http://fotos.test/v${i}.jpg`,
    })),
  });

  it('mostra o evento e o termo sem pedir nada antes do aceite', async () => {
    const { html, botao } = await abrir();

    expect(html.querySelector('h1')!.textContent).toContain('Corrida das Araucárias');
    expect(html.textContent).toContain('20 de novembro de 2026');
    expect(html.textContent).toContain('18 de fevereiro de 2027');
    expect(botao('Aceitar e continuar')!.disabled).toBe(true);
    expect(html.querySelector('input[type=file]')).toBeNull();
  });

  it('evento fechado, rascunho ou inexistente mostram a mesma tela', async () => {
    const { html } = await abrir(null);

    expect(html.querySelector('h1')!.textContent).toContain('indisponível');
    expect(html.textContent).not.toContain('Aceitar');
  });

  it('aceitar registra o consentimento e guarda o comprovante só na aba', async () => {
    const { tela, html, botao } = await abrir();

    html.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await tela.whenStable();
    botao('Aceitar e continuar')!.click();
    servidor
      .expectOne(`${URL_EVENTO}/consentimentos`)
      .flush({ comprovante: 'id.segredo', versaoTermo: '1.0', finalidade: 'x', registradoEm: 'x' });
    await tela.whenStable();

    expect(comprovantes.ler(CODIGO)).toBe('id.segredo');
    expect(localStorage.length).toBe(0);
    expect(html.querySelector('input[type=file]')).not.toBeNull();
  });

  it('se o registro do aceite falhar, mostra o motivo, não guarda nada e deixa tentar de novo', async () => {
    const { tela, html, botao } = await abrir();
    html.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await tela.whenStable();

    botao('Aceitar e continuar')!.click();
    servidor
      .expectOne(`${URL_EVENTO}/consentimentos`)
      .flush({ title: 'Tente de novo em instantes.' }, { status: 503, statusText: 'x' });
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')!.textContent).toContain('Tente de novo');
    expect(comprovantes.ler(CODIGO)).toBeNull();
    expect(html.querySelector('input[type=file]')).toBeNull();
    expect(botao('Aceitar e continuar')!.disabled).toBe(false);
  });

  it('com comprovante guardado vai direto para a selfie', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');

    const { html } = await abrir();

    expect(html.querySelector('input[type=file]')).not.toBeNull();
    expect(html.textContent).not.toContain('Li e aceito');
  });

  it('busca com o comprovante no cabeçalho e mostra só as miniaturas encontradas', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();
    expect(ctx.botao('Buscar minhas fotos')!.disabled).toBe(true);

    await escolherSelfie(ctx);
    expect(ctx.html.querySelector('.previa')!.getAttribute('src')).toBe('blob:previa');
    ctx.botao('Buscar minhas fotos')!.click();

    const pedido = servidor.expectOne(`${URL_EVENTO}/busca`);
    expect(pedido.request.headers.get('X-Consentimento')).toBe('id.segredo');
    expect((pedido.request.body as FormData).get('selfie')).toBeInstanceOf(Blob);
    pedido.flush(busca(2));
    await ctx.tela.whenStable();

    expect(ctx.html.querySelector('h2')!.textContent).toContain('2 fotos encontradas');
    expect(ctx.html.querySelectorAll('.grade img')).toHaveLength(2);
    expect(ctx.html.textContent).toContain("marca d'água");
  });

  it('sem fotos, orienta a tentar de novo', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();
    await escolherSelfie(ctx);
    ctx.botao('Buscar minhas fotos')!.click();

    servidor.expectOne(`${URL_EVENTO}/busca`).flush(busca(0));
    await ctx.tela.whenStable();

    expect(ctx.html.textContent).toContain('Não encontramos fotos suas');
    expect(ctx.botao('Buscar com outra selfie')).toBeDefined();
  });

  it('mostra o motivo quando a selfie não serve e deixa tentar outra', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();
    await escolherSelfie(ctx);
    ctx.botao('Buscar minhas fotos')!.click();

    servidor
      .expectOne(`${URL_EVENTO}/busca`)
      .flush({ title: 'Não encontramos um rosto na selfie.' }, { status: 422, statusText: 'x' });
    await ctx.tela.whenStable();

    expect(ctx.html.querySelector('[role=alert]')!.textContent).toContain('rosto na selfie');
    expect(ctx.botao('Buscar minhas fotos')!.disabled).toBe(false);
  });

  it('se o comprovante deixou de valer, volta ao termo e apaga o que guardou', async () => {
    comprovantes.gravar(CODIGO, 'id.antigo');
    const ctx = await abrir();
    await escolherSelfie(ctx);
    ctx.botao('Buscar minhas fotos')!.click();

    servidor
      .expectOne(`${URL_EVENTO}/busca`)
      .flush({ title: 'É preciso aceitar o termo.' }, { status: 403, statusText: 'x' });
    await ctx.tela.whenStable();

    expect(comprovantes.ler(CODIGO)).toBeNull();
    expect(ctx.html.textContent).toContain('não vale mais');
    expect(ctx.botao('Aceitar e continuar')).toBeDefined();
  });

  it('revogar pede confirmação, avisa a api e volta ao termo', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();

    ctx.botao('Revogar meu consentimento')!.click();
    const pedido = servidor.expectOne('/api/publico/consentimentos');
    expect(pedido.request.method).toBe('DELETE');
    expect(pedido.request.headers.get('X-Consentimento')).toBe('id.segredo');
    pedido.flush(null);
    await ctx.tela.whenStable();

    expect(comprovantes.ler(CODIGO)).toBeNull();
    expect(ctx.html.textContent).toContain('Consentimento revogado');
  });

  it('não revoga se a pessoa desistir', async () => {
    perguntar.mockReturnValue(of(false));
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();

    ctx.botao('Revogar meu consentimento')!.click();

    servidor.expectNone('/api/publico/consentimentos');
    expect(comprovantes.ler(CODIGO)).toBe('id.segredo');
  });

  it('apagar os rostos usa a selfie e conta quantos foram removidos', async () => {
    comprovantes.gravar(CODIGO, 'id.segredo');
    const ctx = await abrir();
    expect(ctx.botao('Apagar meus rostos')!.disabled).toBe(true);
    await escolherSelfie(ctx);

    ctx.botao('Apagar meus rostos')!.click();
    const pedido = servidor.expectOne(`${URL_EVENTO}/exclusao`);
    expect(pedido.request.headers.get('X-Consentimento')).toBe('id.segredo');
    pedido.flush({ rostosRemovidos: 3 });
    await ctx.tela.whenStable();

    expect(comprovantes.ler(CODIGO)).toBeNull();
    expect(ctx.html.textContent).toContain('3 rostos apagados');
  });

  describe('compra', () => {
    async function comResultado(total = 3) {
      comprovantes.gravar(CODIGO, 'id.segredo');
      const ctx = await abrir();
      await escolherSelfie(ctx);
      ctx.botao('Buscar minhas fotos')!.click();
      servidor.expectOne(`${URL_EVENTO}/busca`).flush(busca(total));
      await ctx.tela.whenStable();
      const marcar = async (indices: number[]) => {
        const caixas = ctx.html.querySelectorAll<HTMLInputElement>('.grade input[type=checkbox]');
        indices.forEach((i) => caixas[i].click());
        await ctx.tela.whenStable();
      };
      return { ...ctx, marcar };
    }

    it('só deixa comprar com fotos marcadas e soma pelo preço do evento', async () => {
      const ctx = await comResultado();
      expect(ctx.botao('Comprar')!.disabled).toBe(true);
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('0 fotos');

      await ctx.marcar([0, 2]);

      const carrinho = ctx.html.querySelector('.carrinho')!.textContent!.replace(/\u00a0/g, ' ');
      expect(carrinho).toContain('2 fotos');
      expect(carrinho).toContain('R$ 25,00');
      expect(ctx.botao('Comprar')!.disabled).toBe(false);
    });

    it('não deixa passar de 100 fotos por pedido, nem marcando uma a uma nem todas de uma vez', async () => {
      const ctx = await comResultado(120);
      expect(ctx.html.textContent).toContain('até 100 fotos');

      ctx.botao('Marcar todas')!.click();
      await ctx.tela.whenStable();
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('100 fotos');

      // a 101ª não entra, mas desmarcar uma abre vaga
      const caixas = ctx.html.querySelectorAll<HTMLInputElement>('.grade input[type=checkbox]');
      caixas[100].click();
      await ctx.tela.whenStable();
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('100 fotos');

      caixas[0].click();
      await ctx.tela.whenStable();
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('99 fotos');
    });

    it('marcar todas e limpar', async () => {
      const ctx = await comResultado();

      ctx.botao('Marcar todas')!.click();
      await ctx.tela.whenStable();
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('3 fotos');

      ctx.botao('Limpar')!.click();
      await ctx.tela.whenStable();
      expect(ctx.html.querySelector('.carrinho')!.textContent).toContain('0 fotos');
    });

    it('pede o e-mail, cria o pedido com o consentimento e leva à página do pedido com o token no fragmento', async () => {
      const ctx = await comResultado();
      await ctx.marcar([0, 1]);
      ctx.botao('Comprar')!.click();
      await ctx.tela.whenStable();
      expect(ctx.botao('Gerar o Pix')!.disabled).toBe(true);

      const campo = ctx.html.querySelector<HTMLInputElement>('input[type=email]')!;
      campo.value = 'ana@exemplo.com';
      campo.dispatchEvent(new Event('input'));
      await ctx.tela.whenStable();
      ctx.botao('Gerar o Pix')!.click();

      const pedido = servidor.expectOne(`${URL_EVENTO}/pedidos`);
      expect(pedido.request.headers.get('X-Consentimento')).toBe('id.segredo');
      // o preço não vai no corpo: só as fotos e o e-mail
      expect(pedido.request.body).toEqual({ fotoIds: ['f0', 'f1'], email: 'ana@exemplo.com' });
      pedido.flush({ token: 'abc.def', pedido: { id: 'p1' } });
      await ctx.tela.whenStable();

      expect(navegar).toHaveBeenCalledWith(['/pedido', 'p1'], { fragment: 'abc.def' });
    });

    it('e-mail inválido não deixa gerar o Pix', async () => {
      const ctx = await comResultado();
      await ctx.marcar([0]);
      ctx.botao('Comprar')!.click();
      await ctx.tela.whenStable();

      const campo = ctx.html.querySelector<HTMLInputElement>('input[type=email]')!;
      campo.value = 'isto-nao-e-email';
      campo.dispatchEvent(new Event('input'));
      await ctx.tela.whenStable();

      expect(ctx.botao('Gerar o Pix')!.disabled).toBe(true);
    });

    it('mostra o motivo quando o servidor recusa o pedido e deixa tentar de novo', async () => {
      const ctx = await comResultado();
      await ctx.marcar([0]);
      ctx.botao('Comprar')!.click();
      await ctx.tela.whenStable();
      const campo = ctx.html.querySelector<HTMLInputElement>('input[type=email]')!;
      campo.value = 'ana@exemplo.com';
      campo.dispatchEvent(new Event('input'));
      await ctx.tela.whenStable();
      ctx.botao('Gerar o Pix')!.click();

      servidor
        .expectOne(`${URL_EVENTO}/pedidos`)
        .flush({ title: 'O pagamento está indisponível agora.' }, { status: 503, statusText: 'x' });
      await ctx.tela.whenStable();

      expect(ctx.html.querySelector('[role=alert]')!.textContent).toContain('indisponível');
      expect(ctx.botao('Gerar o Pix')!.disabled).toBe(false);
      expect(navegar).not.toHaveBeenCalled();
    });
  });
});
