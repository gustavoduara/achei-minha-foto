import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, debounceTime } from 'rxjs';
import { FotosApi } from '../../../core/api/fotos-api';
import { Foto, ProgressoDoEvento, ResumoDoEvento, StatusFoto } from '../../../core/api/modelos';
import { mensagemDeErro } from '../../../core/erros/mensagem-de-erro';
import { Confirmacao } from '../../../shared/confirmacao';
import { FilaDeEnvio } from '../envio/fila-de-envio';
import { ProgressoAoVivo } from '../progresso/progresso-ao-vivo';

@Component({
  selector: 'app-fotos-do-evento',
  imports: [MatButtonModule, MatPaginatorModule, MatProgressBarModule],
  templateUrl: './fotos-do-evento.html',
  styleUrl: './fotos-do-evento.scss',
  providers: [ProgressoAoVivo],
})
export class FotosDoEvento implements OnInit {
  private readonly api = inject(FotosApi);
  private readonly confirmacao = inject(Confirmacao);
  protected readonly progresso = inject(ProgressoAoVivo);

  readonly eventoId = input.required<string>();

  protected readonly nomeDoStatus: Record<StatusFoto, string> = {
    Pendente: 'Na fila',
    Processando: 'Procurando rostos',
    Indexada: 'Pronta',
    Falhou: 'Falhou',
  };
  protected readonly fotos = signal<Foto[]>([]);
  protected readonly resumo = signal<ResumoDoEvento | null>(null);
  protected readonly total = signal(0);
  protected readonly pagina = signal(1);
  protected readonly tamanho = signal(30);
  protected readonly erro = signal<string | null>(null);
  protected readonly percentual = computed(() => {
    const r = this.resumo();
    return r?.total ? Math.round((100 * (r.indexadas + r.falharam)) / r.total) : 0;
  });

  constructor() {
    this.progresso.mensagens
      .pipe(takeUntilDestroyed())
      .subscribe((mensagem) => this.aplicar(mensagem));
    this.progresso.sincronizar.pipe(takeUntilDestroyed()).subscribe(() => this.carregar());
    // um lote aceita muitas fotos seguidas: recarrega quando o ritmo diminui
    inject(FilaDeEnvio)
      .aceitas.pipe(debounceTime(1000), takeUntilDestroyed())
      .subscribe(() => this.carregar());
  }

  ngOnInit(): void {
    this.carregar();
    void this.progresso.ligar(this.eventoId());
  }

  protected carregar(): void {
    const id = this.eventoId();
    this.erro.set(null);
    this.api.listar(id, this.pagina(), this.tamanho()).subscribe({
      next: (resposta) => {
        this.fotos.set(resposta.itens);
        this.total.set(resposta.total);
      },
      error: (falha) => this.erro.set(mensagemDeErro(falha)),
    });
    this.api.resumo(id).subscribe({
      next: (resumo) => this.resumo.set(resumo),
      error: (falha) => this.erro.set(mensagemDeErro(falha)),
    });
  }

  protected mudarDePagina(evento: PageEvent): void {
    this.pagina.set(evento.pageIndex + 1);
    this.tamanho.set(evento.pageSize);
    this.carregar();
  }

  protected reprocessar(foto: Foto): void {
    this.agir(this.api.reprocessar(this.eventoId(), foto.id));
  }

  protected reprocessarFalhas(): void {
    this.agir(this.api.reprocessarFalhas(this.eventoId()));
  }

  protected excluir(foto: Foto): void {
    this.confirmacao
      .perguntar({
        titulo: 'Excluir a foto?',
        texto: `"${foto.nomeOriginal}" será apagada do evento. Não dá para desfazer.`,
        confirmar: 'Excluir',
      })
      .subscribe((sim) => {
        if (sim) {
          this.agir(this.api.excluir(this.eventoId(), foto.id));
        }
      });
  }

  private agir(pedido: Observable<unknown>): void {
    this.erro.set(null);
    pedido.subscribe({
      next: () => this.carregar(),
      error: (falha) => this.erro.set(mensagemDeErro(falha)),
    });
  }

  private aplicar({ foto, resumo }: ProgressoDoEvento): void {
    this.resumo.set(resumo);
    this.fotos.update((fotos) =>
      fotos.map((atual) =>
        atual.id === foto.fotoId
          ? {
              ...atual,
              status: foto.status,
              quantidadeRostos: foto.quantidadeRostos,
              motivoDaFalha: foto.motivo,
            }
          : atual,
      ),
    );
  }
}
