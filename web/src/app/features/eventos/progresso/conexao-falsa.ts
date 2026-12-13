import { Conexao } from './conexao';

/** Só para testes: guarda o que foi chamado e deixa disparar os eventos do servidor. */
export class ConexaoFalsa implements Conexao {
  readonly chamadas: unknown[][] = [];
  falharAoIniciar = false;
  parada = false;
  inicios = 0;
  private tratadores = new Map<string, (dados: unknown) => void>();
  private reconectou: () => void = () => undefined;
  private fechou: () => void = () => undefined;

  on(nome: string, tratar: (dados: never) => void): void {
    this.tratadores.set(nome, tratar as (dados: unknown) => void);
  }

  onreconnected(tratar: () => void): void {
    this.reconectou = tratar;
  }

  onclose(tratar: () => void): void {
    this.fechou = tratar;
  }

  async start(): Promise<void> {
    this.inicios++;
    if (this.falharAoIniciar) {
      throw new Error('sem rede');
    }
  }

  async stop(): Promise<void> {
    this.parada = true;
    this.fechou();
  }

  async invoke(nome: string, ...args: unknown[]): Promise<unknown> {
    this.chamadas.push([nome, ...args]);
    return undefined;
  }

  receber(nome: string, dados: unknown): void {
    this.tratadores.get(nome)?.(dados);
  }

  simularReconexao(): void {
    this.reconectou();
  }

  simularQueda(): void {
    this.fechou();
  }
}
