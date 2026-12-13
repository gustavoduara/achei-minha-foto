import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { EventosApi } from '../../../core/api/eventos-api';
import { Evento } from '../../../core/api/modelos';
import { mensagemDeErro } from '../../../core/erros/mensagem-de-erro';
import { Confirmacao } from '../../../shared/confirmacao';
import { NOME_DO_STATUS } from '../status';
import { Compartilhar } from './compartilhar';

@Component({
  selector: 'app-detalhe-do-evento',
  imports: [
    Compartilhar,
    CurrencyPipe,
    DatePipe,
    MatButtonModule,
    MatProgressBarModule,
    RouterLink,
  ],
  templateUrl: './detalhe-do-evento.html',
})
export class DetalheDoEvento implements OnInit {
  private readonly api = inject(EventosApi);
  private readonly router = inject(Router);
  private readonly confirmacao = inject(Confirmacao);

  readonly id = input.required<string>();

  protected readonly nomeDoStatus = NOME_DO_STATUS;
  protected readonly evento = signal<Evento | null>(null);
  protected readonly ocupado = signal(true);
  protected readonly erro = signal<string | null>(null);
  protected readonly aberto = computed(() => this.evento()?.status !== 'Encerrado');

  ngOnInit(): void {
    this.executar(this.api.obter(this.id()), (evento) => this.evento.set(evento));
  }

  protected publicar(): void {
    this.executar(this.api.publicar(this.id()), (evento) => this.evento.set(evento));
  }

  protected encerrar(): void {
    this.confirmacao
      .perguntar({
        titulo: 'Encerrar o evento?',
        texto:
          'Os convidados deixam de buscar fotos e não será possível enviar nem editar. Não dá para desfazer.',
        confirmar: 'Encerrar',
      })
      .subscribe((sim) => {
        if (sim) {
          this.executar(this.api.encerrar(this.id()), (evento) => this.evento.set(evento));
        }
      });
  }

  protected excluir(): void {
    this.confirmacao
      .perguntar({
        titulo: 'Excluir o rascunho?',
        texto: 'O evento será apagado. Não dá para desfazer.',
        confirmar: 'Excluir',
      })
      .subscribe((sim) => {
        if (sim) {
          this.executar(this.api.excluir(this.id()), () => void this.router.navigate(['/eventos']));
        }
      });
  }

  private executar<T>(pedido: Observable<T>, aoConcluir: (resultado: T) => void): void {
    this.ocupado.set(true);
    this.erro.set(null);
    pedido.subscribe({
      next: (resultado) => {
        this.ocupado.set(false);
        aoConcluir(resultado);
      },
      error: (falha) => {
        this.ocupado.set(false);
        this.erro.set(mensagemDeErro(falha));
      },
    });
  }
}
