import { HttpErrorResponse } from '@angular/common/http';
import { mensagemDeErro } from './mensagem-de-erro';

const erro = (status: number, corpo: unknown = null) =>
  new HttpErrorResponse({ status, error: corpo });

describe('mensagem de erro', () => {
  it('usa os erros de campo quando existem', () => {
    const corpo = { title: 'Há campos inválidos.', errors: { Nome: ['Informe o nome.'] } };

    expect(mensagemDeErro(erro(400, corpo))).toBe('Informe o nome.');
  });

  it('usa o título do problema', () => {
    expect(mensagemDeErro(erro(422, { title: 'Preço inválido.' }))).toBe('Preço inválido.');
  });

  it.each([
    [0, 'Sem conexão'],
    [429, 'Muitas tentativas'],
    [500, 'O servidor teve um problema'],
  ])('explica o status %i', (status, trecho) => {
    expect(mensagemDeErro(erro(status, { title: 'detalhe interno' }))).toContain(trecho);
  });

  it('trata o que não é erro de http', () => {
    expect(mensagemDeErro(new Error('boom'))).toBe('Algo deu errado. Tente novamente.');
  });
});
