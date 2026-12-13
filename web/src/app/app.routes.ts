import { Routes } from '@angular/router';
import { somenteVisitante } from './core/sessao/guardas';

export const routes: Routes = [
  {
    path: 'entrar',
    canActivate: [somenteVisitante],
    title: 'Entrar · Achei Minha Foto',
    loadComponent: () => import('./features/conta/entrar').then((m) => m.Entrar),
  },
  {
    path: 'criar-conta',
    canActivate: [somenteVisitante],
    title: 'Criar conta · Achei Minha Foto',
    loadComponent: () => import('./features/conta/criar-conta').then((m) => m.CriarConta),
  },
  { path: '', pathMatch: 'full', redirectTo: 'eventos' },
  { path: '**', redirectTo: 'eventos' },
];
