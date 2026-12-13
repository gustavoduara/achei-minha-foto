import { DOCUMENT } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { toDataURL } from 'qrcode';

/** Link e QR code que o fotógrafo entrega aos convidados. */
@Component({
  selector: 'app-compartilhar',
  imports: [MatButtonModule],
  template: `
    <h2>Link para os convidados</h2>
    <p class="link">
      <a [href]="link()" target="_blank" rel="noopener">{{ link() }}</a>
    </p>
    <p>
      Código do evento: <strong>{{ codigo() }}</strong>
    </p>
    <div class="acoes">
      <button matButton="outlined" type="button" (click)="copiar()">Copiar link</button>
      @if (qr(); as imagem) {
        <a matButton="outlined" [href]="imagem" [download]="'qrcode-' + codigo() + '.png'">
          Baixar QR code
        </a>
      }
      <span role="status">{{ aviso() }}</span>
    </div>
    @if (qr(); as imagem) {
      <img [src]="imagem" alt="QR code do link do evento" width="220" height="220" />
    }
  `,
  styles: `
    .link {
      overflow-wrap: anywhere;
    }

    img {
      display: block;
      margin-top: 0.75rem;
    }
  `,
})
export class Compartilhar {
  readonly codigo = input.required<string>();

  private readonly documento = inject(DOCUMENT);

  protected readonly link = computed(() => `${this.documento.location.origin}/e/${this.codigo()}`);
  protected readonly qr = signal<string | null>(null);
  protected readonly aviso = signal('');

  constructor() {
    effect(() => {
      // gerado no próprio navegador: o link não passa por serviço de terceiros
      toDataURL(this.link(), { width: 440, margin: 2 }).then(
        (imagem) => this.qr.set(imagem),
        () => this.qr.set(null),
      );
    });
  }

  protected copiar(): void {
    const copia = navigator.clipboard?.writeText(this.link()) ?? Promise.reject();
    copia.then(
      () => this.aviso.set('Link copiado.'),
      () => this.aviso.set('Não foi possível copiar. Selecione o link e copie.'),
    );
  }
}
