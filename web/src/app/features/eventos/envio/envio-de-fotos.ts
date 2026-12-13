import { Component, HostListener, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { EstadoDoEnvio, FilaDeEnvio, TIPOS_ACEITOS } from './fila-de-envio';

@Component({
  selector: 'app-envio-de-fotos',
  imports: [MatButtonModule, MatProgressBarModule],
  templateUrl: './envio-de-fotos.html',
  styleUrl: './envio-de-fotos.scss',
})
export class EnvioDeFotos {
  protected readonly fila = inject(FilaDeEnvio);
  protected readonly tipos = TIPOS_ACEITOS.join(',');
  protected readonly nomeDoEstado: Record<EstadoDoEnvio, string> = {
    'na-fila': 'Na fila',
    enviando: 'Enviando',
    enviada: 'Enviada',
    recusada: 'Recusada',
    falhou: 'Falhou',
    cancelada: 'Cancelada',
  };

  protected escolher(campo: HTMLInputElement): void {
    this.fila.adicionar(campo.files ?? []);
    // permite escolher o mesmo arquivo outra vez
    campo.value = '';
  }

  protected soltar(evento: DragEvent): void {
    evento.preventDefault();
    this.fila.adicionar(evento.dataTransfer?.files ?? []);
  }

  /** O navegador pergunta antes de fechar a aba com envio pela metade. */
  @HostListener('window:beforeunload', ['$event'])
  protected avisarAoSair(evento: BeforeUnloadEvent): void {
    if (this.fila.ocupada()) {
      evento.preventDefault();
    }
  }
}
