import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  ElementRef,
  computed,
  OnDestroy,
  OnInit,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable } from 'rxjs';
import { Busca, EventoPublico } from '../../core/api/modelos';
import { PublicoApi } from '../../core/api/publico-api';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';
import { Confirmacao } from '../../shared/confirmacao';
import { ComprovanteGuardado } from './comprovante-guardado';
import { reduzirSelfie } from './reduzir-selfie';

export type Passo = 'carregando' | 'indisponivel' | 'termo' | 'selfie' | 'resultado' | 'compra';

/** O mesmo limite da API. */
const MAXIMO_POR_PEDIDO = 100;

const formatoDeEmail = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

@Component({
  selector: 'app-pagina-do-evento',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, MatCheckboxModule, MatProgressBarModule],
  templateUrl: './pagina-do-evento.html',
  styleUrl: './pagina-do-evento.scss',
})
export class PaginaDoEvento implements OnInit, OnDestroy {
  private readonly api = inject(PublicoApi);
  private readonly comprovantes = inject(ComprovanteGuardado);
  private readonly confirmacao = inject(Confirmacao);
  private readonly titulo = inject(Title);
  private readonly rotas = inject(Router);

  /** Código de acesso, vindo da rota. */
  readonly codigo = input.required<string>();

  private readonly cabecalho = viewChild<ElementRef<HTMLElement>>('foco');

  protected readonly passo = signal<Passo>('carregando');
  protected readonly evento = signal<EventoPublico | null>(null);
  protected readonly aceitou = signal(false);
  protected readonly ocupado = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly aviso = signal<string | null>(null);
  protected readonly selfie = signal<Blob | null>(null);
  protected readonly previa = signal<string | null>(null);
  protected readonly resultado = signal<Busca | null>(null);
  protected readonly selecionadas = signal<ReadonlySet<string>>(new Set());
  protected readonly email = signal('');

  protected readonly maximoPorPedido = MAXIMO_POR_PEDIDO;
  protected readonly total = computed(
    () => this.selecionadas().size * (this.evento()?.precoPorFoto ?? 0),
  );
  protected readonly emailValido = computed(() => formatoDeEmail.test(this.email().trim()));

  ngOnInit(): void {
    this.api.evento(this.codigo()).subscribe({
      next: (evento) => {
        this.evento.set(evento);
        this.titulo.setTitle(`${evento.nome} · Achei Minha Foto`);
        this.ir(this.comprovantes.ler(this.codigo()) ? 'selfie' : 'termo');
      },
      // não diz por que: rascunho, encerrado e inexistente são o mesmo caso (ADR 17)
      error: () => this.ir('indisponivel'),
    });
  }

  ngOnDestroy(): void {
    this.descartarSelfie();
  }

  protected aceitarTermo(): void {
    this.executar(this.api.consentir(this.codigo()), (consentimento) => {
      this.comprovantes.gravar(this.codigo(), consentimento.comprovante);
      this.aviso.set(null);
      this.ir('selfie');
    });
  }

  protected async escolherSelfie(campo: HTMLInputElement): Promise<void> {
    const arquivo = campo.files?.[0];
    campo.value = '';
    if (!arquivo) {
      return;
    }
    if (!arquivo.type.startsWith('image/')) {
      this.erro.set('Escolha uma foto (JPEG, PNG ou WebP).');
      return;
    }

    this.erro.set(null);
    this.descartarSelfie();
    const reduzida = await reduzirSelfie(arquivo);
    this.selfie.set(reduzida);
    if (typeof URL.createObjectURL === 'function') {
      this.previa.set(URL.createObjectURL(reduzida));
    }
  }

  protected buscar(): void {
    const selfie = this.selfie();
    const comprovante = this.comprovantes.ler(this.codigo());
    if (!selfie || !comprovante) {
      return;
    }
    this.executar(this.api.buscar(this.codigo(), selfie, comprovante), (busca) => {
      this.resultado.set(busca);
      this.ir('resultado');
    });
  }

  protected alternar(id: string, marcada: boolean): void {
    const novas = new Set(this.selecionadas());
    if (!marcada) {
      novas.delete(id);
    } else if (novas.size < MAXIMO_POR_PEDIDO) {
      novas.add(id);
    }
    this.selecionadas.set(novas);
  }

  protected selecionarTodas(): void {
    const fotos = (this.resultado()?.fotos ?? []).slice(0, MAXIMO_POR_PEDIDO);
    this.selecionadas.set(new Set(fotos.map((foto) => foto.id)));
  }

  protected limparSelecao(): void {
    this.selecionadas.set(new Set());
  }

  protected irParaCompra(): void {
    this.erro.set(null);
    this.ir('compra');
  }

  protected voltarParaFotos(): void {
    this.erro.set(null);
    this.ir('resultado');
  }

  /** Cria o pedido e leva para a tela do Pix; o token vai no fragmento, que o servidor nunca recebe. */
  protected pagar(): void {
    const comprovante = this.comprovantes.ler(this.codigo());
    if (!comprovante || !this.emailValido() || this.selecionadas().size === 0) {
      return;
    }
    this.executar(
      this.api.criarPedido(
        this.codigo(),
        [...this.selecionadas()],
        this.email().trim(),
        comprovante,
      ),
      (criado) =>
        void this.rotas.navigate(['/pedido', criado.pedido.id], { fragment: criado.token }),
    );
  }

  protected buscarOutraVez(): void {
    this.selecionadas.set(new Set());
    this.resultado.set(null);
    this.descartarSelfie();
    this.ir('selfie');
  }

  protected revogar(): void {
    this.confirmacao
      .perguntar({
        titulo: 'Revogar o consentimento?',
        texto:
          'Você não poderá mais buscar fotos neste evento sem aceitar o termo de novo. Os rostos que já foram guardados só são apagados se você também pedir a exclusão.',
        confirmar: 'Revogar',
      })
      .subscribe((sim) => {
        const comprovante = this.comprovantes.ler(this.codigo());
        if (sim && comprovante) {
          this.executar(this.api.revogar(comprovante), () =>
            this.voltarAoTermo('Consentimento revogado. Nenhuma busca nova será feita com ele.'),
          );
        }
      });
  }

  protected apagarMeusRostos(): void {
    this.confirmacao
      .perguntar({
        titulo: 'Apagar os seus rostos deste evento?',
        texto:
          'Vamos apagar os rostos parecidos com a sua selfie em todas as fotos do evento e revogar o consentimento. Os rostos de outras pessoas não são afetados. Não dá para desfazer.',
        confirmar: 'Apagar',
      })
      .subscribe((sim) => {
        const selfie = this.selfie();
        const comprovante = this.comprovantes.ler(this.codigo());
        if (sim && selfie && comprovante) {
          this.executar(
            this.api.excluirMeusRostos(this.codigo(), selfie, comprovante),
            ({ rostosRemovidos }) =>
              this.voltarAoTermo(
                rostosRemovidos === 0
                  ? 'Não havia rostos seus guardados neste evento. O consentimento foi revogado.'
                  : `Pronto: ${rostosRemovidos} ${rostosRemovidos === 1 ? 'rosto apagado' : 'rostos apagados'} e o consentimento foi revogado.`,
              ),
          );
        }
      });
  }

  private voltarAoTermo(aviso: string): void {
    this.comprovantes.apagar(this.codigo());
    this.resultado.set(null);
    this.selecionadas.set(new Set());
    this.descartarSelfie();
    this.aceitou.set(false);
    this.aviso.set(aviso);
    this.ir('termo');
  }

  private executar<T>(pedido: Observable<T>, aoConcluir: (resposta: T) => void): void {
    this.ocupado.set(true);
    this.erro.set(null);
    pedido.subscribe({
      next: (resposta) => {
        this.ocupado.set(false);
        aoConcluir(resposta);
      },
      error: (falha: unknown) => {
        this.ocupado.set(false);
        if (falha instanceof HttpErrorResponse && falha.status === 403) {
          // o comprovante não vale mais (revogado, de outra aba ou apagado): aceitar de novo resolve
          this.voltarAoTermo(
            'O seu consentimento não vale mais. Aceite o termo de novo para continuar.',
          );
          return;
        }
        this.erro.set(mensagemDeErro(falha));
      },
    });
  }

  private descartarSelfie(): void {
    const previa = this.previa();
    if (previa) {
      URL.revokeObjectURL(previa);
    }
    this.previa.set(null);
    this.selfie.set(null);
  }

  /** Leva quem usa leitor de tela para o título do novo passo. */
  private ir(passo: Passo): void {
    this.passo.set(passo);
    setTimeout(() => this.cabecalho()?.nativeElement.focus());
  }
}
