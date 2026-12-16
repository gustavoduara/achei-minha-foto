import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Confirmacao } from './confirmacao';

describe('Confirmacao', () => {
  const pergunta = { titulo: 'Excluir foto?', texto: 'Não há volta.', confirmar: 'Excluir' };

  async function responder(botao: 'Voltar' | 'Excluir'): Promise<boolean> {
    const resposta = firstValueFrom(TestBed.inject(Confirmacao).perguntar(pergunta));
    TestBed.tick();
    const dialogo = document.querySelector('mat-dialog-container')!;
    expect(dialogo.textContent).toContain('Não há volta.');
    Array.from(dialogo.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === botao)!
      .click();
    return resposta;
  }

  it('só confirma no botão da ação', async () => {
    expect(await responder('Excluir')).toBe(true);
  });

  it('voltar não confirma', async () => {
    expect(await responder('Voltar')).toBe(false);
  });
});
