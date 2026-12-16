import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  InjectionToken,
  OnInit,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute } from '@angular/router';
import { toDataURL } from 'qrcode';
import { EMPTY, Observable, catchError, exhaustMap, filter, timer } from 'rxjs';
import { Pedido } from '../../../core/api/modelos';
import { PublicoApi } from '../../../core/api/publico-api';
import { mensagemDeErro } from '../../../core/erros/mensagem-de-erro';

/** De quanto em quanto tempo (ms) a tela pergunta se o Pix já foi pago; os testes encurtam. */
export const INTERVALO_DA_CONSULTA_MS = new InjectionToken<number>(
  'intervalo da consulta do pedido',
  {
    providedIn: 'root',
    factory: () => 3000,
  },
);
/** A cada tantas consultas, em vez de só ler o pedido, pede ao provedor que confira (o aviso pode não ter chegado). */
export const CONSULTAS_ATE_CONFERIR = 5;

/**
 * A página do pedido. O token que abre o pedido vem no fragmento do endereço (depois do #), que o
 * navegador não envia ao servidor nem aos sites de onde a pessoa chegou (ADR 20).
 */
@Component({
  selector: 'app-pagina-do-pedido',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, MatProgressBarModule],
  templateUrl: './pagina-do-pedido.html',
  styleUrl: './pagina-do-pedido.scss',
})
export class PaginaDoPedido implements OnInit {
  private readonly api = inject(PublicoApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly intervalo = inject(INTERVALO_DA_CONSULTA_MS);
  private readonly token = inject(ActivatedRoute).snapshot.fragment;

  /** Identificador do pedido, vindo da rota. */
  readonly id = input.required<string>();

  protected readonly pedido = signal<Pedido | null>(null);
  protected readonly carregando = signal(true);
  protected readonly invalido = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly qr = signal<string | null>(null);
  protected readonly copiado = signal(false);

  constructor() {
    effect(() => {
      const pix = this.pedido()?.pixCopiaECola;
      if (!pix) {
        this.qr.set(null);
        return;
      }
      // gerado no próprio navegador: o código Pix não passa por serviço de terceiros
      toDataURL(pix, { width: 360, margin: 2 }).then(
        (imagem) => this.qr.set(imagem),
        () => this.qr.set(null),
      );
    });
  }

  ngOnInit(): void {
    const token = this.token;
    if (!token) {
      this.carregando.set(false);
      this.invalido.set(true);
      return;
    }

    this.acompanhar(this.api.pedido(this.id(), token));

    timer(this.intervalo, this.intervalo)
      .pipe(
        filter(() => this.pedido()?.status === 'AguardandoPagamento'),
        // uma consulta lenta termina antes de a próxima começar
        exhaustMap((n) =>
          (n % CONSULTAS_ATE_CONFERIR === CONSULTAS_ATE_CONFERIR - 1
            ? this.api.conferirPedido(this.id(), token)
            : this.api.pedido(this.id(), token)
          ).pipe(catchError(() => EMPTY)),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((pedido) => this.pedido.set(pedido));
  }

  protected atualizar(): void {
    if (this.token) {
      this.acompanhar(this.api.pedido(this.id(), this.token));
    }
  }

  protected async copiar(): Promise<void> {
    const pix = this.pedido()?.pixCopiaECola;
    if (!pix) {
      return;
    }
    try {
      await navigator.clipboard.writeText(pix);
      this.copiado.set(true);
      setTimeout(() => this.copiado.set(false), 3000);
    } catch {
      this.erro.set('Não foi possível copiar. Selecione o código e copie manualmente.');
    }
  }

  /** Só aparece com o provedor simulado: faz de conta que o Pix foi pago. */
  protected simular(): void {
    if (this.token) {
      this.acompanhar(this.api.simularPagamento(this.id(), this.token));
    }
  }

  private acompanhar(pedido: Observable<Pedido>): void {
    this.ocupado.set(true);
    this.erro.set(null);
    pedido.subscribe({
      next: (resposta) => {
        this.pedido.set(resposta);
        this.carregando.set(false);
        this.ocupado.set(false);
      },
      error: (falha: unknown) => {
        this.carregando.set(false);
        this.ocupado.set(false);
        if (falha instanceof HttpErrorResponse && falha.status === 403) {
          // token errado, de outro pedido ou pedido inexistente: a API responde igual de propósito
          this.invalido.set(true);
          return;
        }
        this.erro.set(mensagemDeErro(falha));
      },
    });
  }
}
