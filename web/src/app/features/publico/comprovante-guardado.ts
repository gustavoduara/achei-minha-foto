import { Injectable } from '@angular/core';

/**
 * Guarda o comprovante do consentimento por evento, só enquanto a aba estiver aberta (ADR 19).
 * Se o navegador bloquear o armazenamento, vale até recarregar a página.
 */
@Injectable({ providedIn: 'root' })
export class ComprovanteGuardado {
  private readonly emMemoria = new Map<string, string>();

  ler(codigo: string): string | null {
    try {
      return sessionStorage.getItem(chave(codigo));
    } catch {
      return this.emMemoria.get(codigo) ?? null;
    }
  }

  gravar(codigo: string, comprovante: string): void {
    this.emMemoria.set(codigo, comprovante);
    try {
      sessionStorage.setItem(chave(codigo), comprovante);
    } catch {
      // fica só em memória
    }
  }

  apagar(codigo: string): void {
    this.emMemoria.delete(codigo);
    try {
      sessionStorage.removeItem(chave(codigo));
    } catch {
      // nada a apagar
    }
  }
}

const chave = (codigo: string) => `achei.comprovante.${codigo}`;
