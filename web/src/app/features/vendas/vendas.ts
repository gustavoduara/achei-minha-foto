import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Vendas as VendasResumo } from '../../core/api/modelos';
import { VendasApi } from '../../core/api/vendas-api';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';

/** O relatório de vendas: só pedidos pagos, e o e-mail do comprador chega mascarado. */
@Component({
  selector: 'app-vendas',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, MatPaginatorModule, MatProgressBarModule],
  templateUrl: './vendas.html',
  styleUrl: './vendas.scss',
})
export class Vendas {
  private readonly api = inject(VendasApi);

  protected readonly resumo = signal<VendasResumo | null>(null);
  protected readonly pagina = signal(1);
  protected readonly tamanho = signal(10);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);

  constructor() {
    this.carregar();
  }

  protected carregar(): void {
    this.carregando.set(true);
    this.erro.set(null);
    this.api.resumir(this.pagina(), this.tamanho()).subscribe({
      next: (resposta) => {
        this.resumo.set(resposta);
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
