import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { EventosApi } from '../../core/api/eventos-api';
import { Evento } from '../../core/api/modelos';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';
import { NOME_DO_STATUS } from './status';

@Component({
  selector: 'app-lista-de-eventos',
  imports: [
    CurrencyPipe,
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatPaginatorModule,
    MatProgressBarModule,
    RouterLink,
  ],
  templateUrl: './lista-de-eventos.html',
  styleUrl: './lista-de-eventos.scss',
})
export class ListaDeEventos {
  private readonly api = inject(EventosApi);

  protected readonly nomeDoStatus = NOME_DO_STATUS;
  protected readonly eventos = signal<Evento[]>([]);
  protected readonly total = signal(0);
  protected readonly pagina = signal(1);
  protected readonly tamanho = signal(12);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);

  constructor() {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.erro.set(null);
    this.api.listar(this.pagina(), this.tamanho()).subscribe({
      next: (resposta) => {
        this.eventos.set(resposta.itens);
        this.total.set(resposta.total);
        this.carregando.set(false);
      },
      error: (falha) => {
        this.erro.set(mensagemDeErro(falha));
        this.carregando.set(false);
      },
    });
  }

  protected mudarDePagina(evento: PageEvent): void {
    this.pagina.set(evento.pageIndex + 1);
    this.tamanho.set(evento.pageSize);
    this.carregar();
  }
}
