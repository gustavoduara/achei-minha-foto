import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Sessao } from './sessao';

/** Só quem pode usar o painel; os demais vão para o login e voltam depois. */
export const exigirPainel: CanActivateFn = (_rota, estado) => {
  const sessao = inject(Sessao);
  return (
    sessao.podeUsarPainel() ||
    inject(Router).createUrlTree(['/entrar'], { queryParams: { voltar: estado.url } })
  );
};

/** Quem já entrou não precisa ver o login de novo. */
export const somenteVisitante: CanActivateFn = () => {
  const sessao = inject(Sessao);
  return !sessao.podeUsarPainel() || inject(Router).createUrlTree(['/eventos']);
};
