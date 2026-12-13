import { Injectable } from '@angular/core';

const CHAVE = 'achei.refresh';

/**
 * Guarda só o refresh token (ADR 18). Navegação privada e bloqueio de armazenamento fazem o
 * localStorage lançar erro: nesse caso a sessão vale até a página ser recarregada.
 */
@Injectable({ providedIn: 'root' })
export class ArmazenamentoDaSessao {
  private emMemoria: string | null = null;

  ler(): string | null {
    try {
      return localStorage.getItem(CHAVE);
    } catch {
      return this.emMemoria;
    }
  }

  gravar(token: string): void {
    this.emMemoria = token;
    try {
      localStorage.setItem(CHAVE, token);
    } catch {
      // fica só em memória
    }
  }

  limpar(): void {
    this.emMemoria = null;
    try {
      localStorage.removeItem(CHAVE);
    } catch {
      // nada a limpar
    }
  }
}
