import { Injectable, OnDestroy, inject, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { ProgressoDoEvento } from '../../../core/api/modelos';
import { Sessao } from '../../../core/sessao/sessao';
import { CRIAR_CONEXAO, Conexao } from './conexao';

export const ESPERA_PARA_RECONECTAR = 5000;

/** Acompanha a indexação de um evento em tempo real (ADR 16). */
@Injectable()
export class ProgressoAoVivo implements OnDestroy {
  private readonly criar = inject(CRIAR_CONEXAO);
  private readonly sessao = inject(Sessao);

  private readonly aoVivo = signal(false);
  private readonly mensagem = new Subject<ProgressoDoEvento>();
  private readonly sincronia = new Subject<void>();
  private conexao: Conexao | null = null;
  private tentativa: ReturnType<typeof setTimeout> | undefined;

  readonly conectado = this.aoVivo.asReadonly();
  readonly mensagens = this.mensagem.asObservable();
  /** Emite a cada (re)conexão: o que aconteceu no intervalo precisa ser buscado na API. */
  readonly sincronizar = this.sincronia.asObservable();

  async ligar(eventoId: string): Promise<void> {
    const conexao = this.criar(() => this.sessao.tokenAtualizado());
    this.conexao = conexao;

    const entrar = async () => {
      await conexao.invoke('EntrarNoEvento', eventoId);
      this.aoVivo.set(true);
      this.sincronia.next();
    };
    let aberta = false;
    const iniciar = async () => {
      try {
        // se só a entrada no grupo falhou, a conexão já está aberta e não pode ser iniciada de novo
        if (!aberta) {
          await conexao.start();
          aberta = true;
        }
        await entrar();
      } catch {
        this.tentarMaisTarde(conexao, iniciar);
      }
    };

    conexao.on('ProgressoAtualizado', (dados: ProgressoDoEvento) => this.mensagem.next(dados));
    // o grupo do evento se perde na reconexão
    conexao.onreconnected(() => void entrar().catch(() => this.tentarMaisTarde(conexao, iniciar)));
    conexao.onclose(() => {
      aberta = false;
      this.tentarMaisTarde(conexao, iniciar);
    });
    await iniciar();
  }

  ngOnDestroy(): void {
    clearTimeout(this.tentativa);
    const conexao = this.conexao;
    this.conexao = null;
    void conexao?.stop().catch(() => undefined);
  }

  private tentarMaisTarde(conexao: Conexao, iniciar: () => Promise<void>): void {
    this.aoVivo.set(false);
    // depois de ngOnDestroy a conexão fechou porque pedimos
    if (this.conexao !== conexao) {
      return;
    }
    clearTimeout(this.tentativa);
    this.tentativa = setTimeout(() => void iniciar(), ESPERA_PARA_RECONECTAR);
  }
}
