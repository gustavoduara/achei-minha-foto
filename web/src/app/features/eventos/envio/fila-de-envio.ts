import { HttpEventType } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Subject, Subscription } from 'rxjs';
import { FotosApi } from '../../../core/api/fotos-api';
import { mensagemDeErro } from '../../../core/erros/mensagem-de-erro';

/** Os mesmos limites da API: conferir aqui evita gastar o plano de dados à toa. */
export const TIPOS_ACEITOS = ['image/jpeg', 'image/png', 'image/webp'];
export const BYTES_POR_ARQUIVO = 15 * 1024 * 1024;
export const ENVIOS_EM_PARALELO = 3;

export type EstadoDoEnvio =
  'na-fila' | 'enviando' | 'enviada' | 'recusada' | 'falhou' | 'cancelada';

export interface ItemDaFila {
  id: number;
  nome: string;
  arquivo: File;
  estado: EstadoDoEnvio;
  /** De 0 a 100. */
  progresso: number;
  mensagem: string | null;
}

/** Fila de envio de um evento; vive enquanto a tela dele estiver aberta. */
@Injectable()
export class FilaDeEnvio {
  private readonly api = inject(FotosApi);

  private readonly lista = signal<ItemDaFila[]>([]);
  private readonly emAndamento = new Map<number, Subscription>();
  private readonly fotoAceita = new Subject<void>();
  private eventoId = '';
  private proximoId = 0;

  readonly itens = this.lista.asReadonly();
  /** Avisa que a API aceitou uma foto. */
  readonly aceitas = this.fotoAceita.asObservable();
  readonly enviadas = computed(() => this.contar('enviada'));
  readonly comProblema = computed(() => this.contar('recusada') + this.contar('falhou'));
  readonly ocupada = computed(() => this.contar('na-fila') + this.contar('enviando') > 0);

  usarEvento(eventoId: string): void {
    this.eventoId = eventoId;
  }

  adicionar(arquivos: Iterable<File>): void {
    const novos = Array.from(arquivos, (arquivo): ItemDaFila => {
      const motivo = motivoDeRecusa(arquivo);
      return {
        id: ++this.proximoId,
        nome: arquivo.name,
        arquivo,
        estado: motivo ? 'recusada' : 'na-fila',
        progresso: 0,
        mensagem: motivo,
      };
    });
    this.lista.update((itens) => [...itens, ...novos]);
    this.avancar();
  }

  cancelar(id: number): void {
    this.emAndamento.get(id)?.unsubscribe();
    this.emAndamento.delete(id);
    this.mudar(id, { estado: 'cancelada', mensagem: null });
    this.avancar();
  }

  cancelarTodas(): void {
    for (const item of this.lista()) {
      if (item.estado === 'na-fila' || item.estado === 'enviando') {
        this.emAndamento.get(item.id)?.unsubscribe();
        this.emAndamento.delete(item.id);
        this.mudar(item.id, { estado: 'cancelada', mensagem: null });
      }
    }
  }

  /** Vale para falha e cancelamento; arquivo recusado continuaria recusado. */
  tentarDeNovo(id: number): void {
    this.mudar(id, { estado: 'na-fila', progresso: 0, mensagem: null });
    this.avancar();
  }

  tentarFalhasDeNovo(): void {
    for (const item of this.lista()) {
      if (item.estado === 'falhou') {
        this.tentarDeNovo(item.id);
      }
    }
  }

  limparConcluidas(): void {
    this.lista.update((itens) =>
      itens.filter((item) => item.estado === 'na-fila' || item.estado === 'enviando'),
    );
  }

  private avancar(): void {
    while (this.emAndamento.size < ENVIOS_EM_PARALELO) {
      const proximo = this.lista().find((item) => item.estado === 'na-fila');
      if (!proximo) {
        return;
      }
      this.enviar(proximo);
    }
  }

  private enviar(item: ItemDaFila): void {
    this.mudar(item.id, { estado: 'enviando' });
    const assinatura = new Subscription();
    this.emAndamento.set(item.id, assinatura);

    const terminar = (mudanca: Partial<ItemDaFila>) => {
      this.emAndamento.delete(item.id);
      this.mudar(item.id, mudanca);
      this.avancar();
    };

    assinatura.add(
      this.api.enviar(this.eventoId, item.arquivo).subscribe({
        next: (evento) => {
          if (evento.type === HttpEventType.UploadProgress && evento.total) {
            this.mudar(item.id, { progresso: Math.round((100 * evento.loaded) / evento.total) });
          } else if (evento.type === HttpEventType.Response) {
            const recusa = evento.body?.recusadas[0];
            terminar(
              recusa
                ? { estado: 'recusada', mensagem: recusa.motivo }
                : { estado: 'enviada', progresso: 100 },
            );
            if (!recusa) {
              this.fotoAceita.next();
            }
          }
        },
        error: (falha) => terminar({ estado: 'falhou', mensagem: mensagemDeErro(falha) }),
      }),
    );
  }

  private mudar(id: number, mudanca: Partial<ItemDaFila>): void {
    this.lista.update((itens) =>
      itens.map((item) => (item.id === id ? { ...item, ...mudanca } : item)),
    );
  }

  private contar(estado: EstadoDoEnvio): number {
    return this.lista().filter((item) => item.estado === estado).length;
  }
}

export function motivoDeRecusa(arquivo: File): string | null {
  if (!TIPOS_ACEITOS.includes(arquivo.type)) {
    return 'Envie fotos JPEG, PNG ou WebP.';
  }
  if (arquivo.size > BYTES_POR_ARQUIVO) {
    return 'A foto passa de 15 MB.';
  }
  return arquivo.size === 0 ? 'O arquivo está vazio.' : null;
}
