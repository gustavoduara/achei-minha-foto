import { Routes } from '@angular/router';
import { exigirPainel, somenteVisitante } from './core/sessao/guardas';
import type { DetalheDoEvento } from './features/eventos/detalhe/detalhe-do-evento';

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
  {
    path: 'eventos',
    canActivate: [exigirPainel],
    children: [
      {
        path: '',
        title: 'Eventos · Achei Minha Foto',
        loadComponent: () =>
          import('./features/eventos/lista-de-eventos').then((m) => m.ListaDeEventos),
      },
      {
        path: 'novo',
        title: 'Novo evento · Achei Minha Foto',
        loadComponent: () =>
          import('./features/eventos/formulario-de-evento').then((m) => m.FormularioDeEvento),
      },
      {
        path: ':id',
        title: 'Evento · Achei Minha Foto',
        // pergunta antes de interromper um envio; a tela decide, para o diálogo ficar fora do pacote inicial
        canDeactivate: [(tela: DetalheDoEvento) => tela.podeSair()],
        loadComponent: () =>
          import('./features/eventos/detalhe/detalhe-do-evento').then((m) => m.DetalheDoEvento),
      },
      {
        path: ':id/editar',
        title: 'Editar evento · Achei Minha Foto',
        loadComponent: () =>
          import('./features/eventos/formulario-de-evento').then((m) => m.FormularioDeEvento),
      },
    ],
  },
  {
    path: 'vendas',
    canActivate: [exigirPainel],
    title: 'Vendas · Achei Minha Foto',
    loadComponent: () => import('./features/vendas/vendas').then((m) => m.Vendas),
  },
  {
    path: 'e/:codigo',
    title: 'Achei Minha Foto',
    loadComponent: () =>
      import('./features/publico/pagina-do-evento').then((m) => m.PaginaDoEvento),
  },
  {
    path: 'pedido/:id',
    title: 'Pedido · Achei Minha Foto',
    loadComponent: () =>
      import('./features/publico/pedido/pagina-do-pedido').then((m) => m.PaginaDoPedido),
  },
  { path: '', pathMatch: 'full', redirectTo: 'eventos' },
  { path: '**', redirectTo: 'eventos' },
];
