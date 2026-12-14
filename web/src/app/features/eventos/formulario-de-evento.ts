import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { EventosApi } from '../../core/api/eventos-api';
import { EventoRequest } from '../../core/api/modelos';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';

/** Os mesmos limites da API. */
export const LIMITES_DO_EVENTO = {
  nome: 150,
  local: 200,
  descricao: 2000,
  preco: 10_000,
  retencaoPadrao: 90,
  retencaoMaxima: 365,
} as const;

@Component({
  selector: 'app-formulario-de-evento',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, RouterLink],
  templateUrl: './formulario-de-evento.html',
})
export class FormularioDeEvento implements OnInit {
  private readonly api = inject(EventosApi);
  private readonly router = inject(Router);

  /** Vem da rota ao editar; ausente ao criar. */
  readonly id = input<string>();

  protected readonly limites = LIMITES_DO_EVENTO;
  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly formulario = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(LIMITES_DO_EVENTO.nome)]],
    data: ['', Validators.required],
    precoPorFoto: [
      null as number | null,
      [Validators.required, Validators.min(0.01), Validators.max(LIMITES_DO_EVENTO.preco)],
    ],
    local: ['', Validators.maxLength(LIMITES_DO_EVENTO.local)],
    descricao: ['', Validators.maxLength(LIMITES_DO_EVENTO.descricao)],
    diasRetencao: [
      LIMITES_DO_EVENTO.retencaoPadrao as number | null,
      [Validators.required, Validators.min(1), Validators.max(LIMITES_DO_EVENTO.retencaoMaxima)],
    ],
  });

  ngOnInit(): void {
    const id = this.id();
    if (!id) {
      return;
    }
    this.enviando.set(true);
    this.api.obter(id).subscribe({
      next: (evento) => {
        this.formulario.patchValue(evento);
        this.enviando.set(false);
      },
      // continua bloqueado: salvar um formulário vazio apagaria os dados do evento
      error: (falha) => this.erro.set(mensagemDeErro(falha)),
    });
  }

  protected salvar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);
    const id = this.id();
    const pedido = id ? this.api.atualizar(id, this.dados()) : this.api.criar(this.dados());
    pedido.subscribe({
      next: (evento) => void this.router.navigate(['/eventos', evento.id]),
      error: (falha) => {
        this.erro.set(mensagemDeErro(falha));
        this.enviando.set(false);
      },
    });
  }

  private dados(): EventoRequest {
    const v = this.formulario.getRawValue();
    return {
      nome: v.nome!.trim(),
      data: v.data!,
      precoPorFoto: v.precoPorFoto!,
      local: v.local?.trim() || null,
      descricao: v.descricao?.trim() || null,
      diasRetencao: v.diasRetencao!,
    };
  }
}
