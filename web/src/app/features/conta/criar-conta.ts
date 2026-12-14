import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';
import { Sessao } from '../../core/sessao/sessao';

/** Mesmo mínimo da API. */
export const SENHA_MINIMA = 10;

@Component({
  selector: 'app-criar-conta',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, RouterLink],
  templateUrl: './criar-conta.html',
  styleUrl: './conta.scss',
})
export class CriarConta {
  private readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  protected readonly senhaMinima = SENHA_MINIMA;
  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly formulario = inject(FormBuilder).nonNullable.group({
    nome: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', [Validators.required, Validators.email]],
    senha: [
      '',
      [Validators.required, Validators.minLength(SENHA_MINIMA), Validators.maxLength(128)],
    ],
  });

  protected criar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);
    this.sessao.cadastrar(this.formulario.getRawValue()).subscribe({
      next: () => void this.router.navigate(['/eventos']),
      error: (falha) => {
        this.erro.set(mensagemDeErro(falha));
        this.enviando.set(false);
      },
    });
  }
}
