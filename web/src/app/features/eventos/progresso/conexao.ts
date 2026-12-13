import { InjectionToken } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';

/** O que usamos de uma conexão SignalR; os testes trocam por uma falsa. */
export interface Conexao {
  on(nome: string, tratar: (dados: never) => void): void;
  onreconnected(tratar: () => void): void;
  onclose(tratar: () => void): void;
  start(): Promise<void>;
  stop(): Promise<void>;
  invoke(nome: string, ...args: unknown[]): Promise<unknown>;
}

export type CriadorDeConexao = (token: () => Promise<string>) => Conexao;

export const CRIAR_CONEXAO = new InjectionToken<CriadorDeConexao>('criar-conexao', {
  providedIn: 'root',
  factory: () => (token) =>
    new HubConnectionBuilder()
      .withUrl('/hubs/progresso', { accessTokenFactory: token })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Error)
      .build(),
});
