import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { Sessao } from './sessao';

/** Rotas de autenticação não levam token nem disparam renovação. */
const SEM_TOKEN = [
  '/api/auth/login',
  '/api/auth/cadastro',
  '/api/auth/refresh',
  '/api/auth/logout',
];

function comToken(pedido: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? pedido.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : pedido;
}

export const sessaoInterceptor: HttpInterceptorFn = (pedido, proximo) => {
  // o token nunca sai para outro endereço (só a própria API) e o convidado não usa token
  if (
    !pedido.url.startsWith('/api/') ||
    pedido.url.startsWith('/api/publico/') ||
    SEM_TOKEN.includes(pedido.url)
  ) {
    return proximo(pedido);
  }

  const sessao = inject(Sessao);
  const router = inject(Router);

  return proximo(comToken(pedido, sessao.tokenDeAcesso())).pipe(
    catchError((erro: unknown) => {
      if (!(erro instanceof HttpErrorResponse) || erro.status !== 401) {
        return throwError(() => erro);
      }
      return sessao.renovar().pipe(
        catchError(() => {
          if (!sessao.autenticado()) {
            void router.navigate(['/entrar']);
          }
          return throwError(() => erro);
        }),
        switchMap((tokens) => proximo(comToken(pedido, tokens.accessToken))),
      );
    }),
  );
};
