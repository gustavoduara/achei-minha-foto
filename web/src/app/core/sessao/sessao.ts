import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, firstValueFrom, from, shareReplay, tap, throwError } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { Tokens, Usuario } from '../api/modelos';
import { ArmazenamentoDaSessao } from './armazenamento-da-sessao';

export interface Cadastro {
  nome: string;
  email: string;
  senha: string;
}

/** Quem usa o painel. O token de acesso vive só em memória. */
@Injectable({ providedIn: 'root' })
export class Sessao {
  private readonly http = inject(HttpClient);
  private readonly armazenamento = inject(ArmazenamentoDaSessao);

  private readonly usuarioAtual = signal<Usuario | null>(null);
  private token: string | null = null;
  private expiraEm = 0;
  private renovacao: Observable<Tokens> | null = null;

  readonly usuario = this.usuarioAtual.asReadonly();
  readonly autenticado = computed(() => this.usuarioAtual() !== null);
  /** Convidados não têm painel: só fotógrafos e administradores. */
  readonly podeUsarPainel = computed(() => {
    const perfil = this.usuarioAtual()?.perfil;
    return perfil === 'Fotografo' || perfil === 'Admin';
  });

  tokenDeAcesso(): string | null {
    return this.token;
  }

  /**
   * Para quem não passa pelo interceptor (a conexão em tempo real): renova antes se o token
   * estiver para vencer.
   */
  async tokenAtualizado(): Promise<string> {
    if (this.token && this.expiraEm - Date.now() > 30_000) {
      return this.token;
    }
    try {
      return (await firstValueFrom(this.renovar())).accessToken;
    } catch {
      return this.token ?? '';
    }
  }

  entrar(email: string, senha: string): Observable<Tokens> {
    return this.http
      .post<Tokens>('/api/auth/login', { email, senha })
      .pipe(tap((tokens) => this.abrir(tokens)));
  }

  cadastrar(dados: Cadastro): Observable<Tokens> {
    return this.http
      .post<Tokens>('/api/auth/cadastro', { ...dados, perfil: 'Fotografo' })
      .pipe(tap((tokens) => this.abrir(tokens)));
  }

  /**
   * Troca o refresh token por um novo par. Chamadas simultâneas compartilham o mesmo pedido,
   * porque o token é de uso único: usá-lo duas vezes derruba a sessão inteira.
   */
  renovar(): Observable<Tokens> {
    if (this.renovacao) {
      return this.renovacao;
    }
    if (!this.armazenamento.ler()) {
      return throwError(() => new HttpErrorResponse({ status: 401 }));
    }

    this.renovacao = from(this.comTravaEntreAbas(() => this.pedirRenovacao())).pipe(
      finalize(() => (this.renovacao = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.renovacao;
  }

  /** Ao abrir o app: recupera a sessão se houver um refresh token válido. */
  async restaurar(): Promise<void> {
    if (!this.armazenamento.ler()) {
      return;
    }
    try {
      await firstValueFrom(this.renovar());
    } catch {
      // sem sessão: a pessoa entra de novo
    }
  }

  sair(): void {
    const refreshToken = this.armazenamento.ler();
    this.encerrar();
    if (refreshToken) {
      // melhor esforço: se falhar, o token expira sozinho
      this.http.post('/api/auth/logout', { refreshToken }).subscribe({ error: () => undefined });
    }
  }

  /** Esquece a sessão neste navegador. */
  encerrar(): void {
    this.token = null;
    this.usuarioAtual.set(null);
    this.armazenamento.limpar();
  }

  private async pedirRenovacao(): Promise<Tokens> {
    // lido dentro da trava: outra aba pode ter acabado de trocar o token
    const refreshToken = this.armazenamento.ler();
    try {
      const tokens = await firstValueFrom(
        this.http.post<Tokens>('/api/auth/refresh', { refreshToken }),
      );
      // se a pessoa saiu enquanto a renovação voltava, não reabre a sessão
      if (this.armazenamento.ler() === refreshToken) {
        this.abrir(tokens);
      }
      return tokens;
    } catch (erro) {
      // só uma recusa de verdade encerra; queda de rede não pode deslogar ninguém
      if (erro instanceof HttpErrorResponse && (erro.status === 401 || erro.status === 400)) {
        this.encerrar();
      }
      throw erro;
    }
  }

  private comTravaEntreAbas<T>(tarefa: () => Promise<T>): Promise<T> {
    return navigator.locks
      ? (navigator.locks.request('achei.sessao', tarefa) as Promise<T>)
      : tarefa();
  }

  private abrir(tokens: Tokens): void {
    this.token = tokens.accessToken;
    this.expiraEm = Date.parse(tokens.expiraEm);
    this.usuarioAtual.set(tokens.usuario);
    this.armazenamento.gravar(tokens.refreshToken);
  }
}
