import { Component, Injectable, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { Observable, map } from 'rxjs';

export interface Pergunta {
  titulo: string;
  texto: string;
  confirmar: string;
}

@Component({
  selector: 'app-dialogo-de-confirmacao',
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>{{ pergunta.titulo }}</h2>
    <mat-dialog-content>{{ pergunta.texto }}</mat-dialog-content>
    <mat-dialog-actions align="end">
      <button matButton type="button" [mat-dialog-close]="false">Voltar</button>
      <button matButton="filled" type="button" [mat-dialog-close]="true">
        {{ pergunta.confirmar }}
      </button>
    </mat-dialog-actions>
  `,
})
export class DialogoDeConfirmacao {
  protected readonly pergunta = inject<Pergunta>(MAT_DIALOG_DATA);
}

/** Pede um sim antes de ações que não têm volta. */
@Injectable({ providedIn: 'root' })
export class Confirmacao {
  private readonly dialogo = inject(MatDialog);

  perguntar(pergunta: Pergunta): Observable<boolean> {
    return this.dialogo
      .open(DialogoDeConfirmacao, { data: pergunta, maxWidth: '28rem' })
      .afterClosed()
      .pipe(map((resposta) => resposta === true));
  }
}
