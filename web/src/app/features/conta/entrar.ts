import { Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { mensagemDeErro } from '../../core/erros/mensagem-de-erro';
import { Sessao } from '../../core/sessao/sessao';

@Component({
  selector: 'app-entrar',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, RouterLink],
  templateUrl: './entrar.html',
  styleUrl: './conta.scss',
})
export class Entrar {
  private readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  /** Página para onde voltar depois de entrar (vem do guard, pela URL). */
  readonly voltar = input<string>();

  protected readonly enviando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly formulario = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    senha: ['', Validators.required],
  });

  protected entrar(): void {
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);
    const { email, senha } = this.formulario.getRawValue();
    this.sessao.entrar(email, senha).subscribe({
      next: () => {
        if (!this.sessao.podeUsarPainel()) {
          this.sessao.sair();
          this.erro.set('Esta conta é de convidado e não tem acesso ao painel.');
          this.enviando.set(false);
          return;
        }
        // só caminhos do próprio app: nada de redirecionar para outro site
        const destino = this.voltar();
        void this.router.navigateByUrl(destino?.startsWith('/') ? destino : '/eventos');
      },
      error: (falha) => {
        this.erro.set(mensagemDeErro(falha));
        this.enviando.set(false);
      },
    });
  }
}
