import { registerLocaleData } from '@angular/common';
import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import localePt from '@angular/common/locales/pt';
import {
  ApplicationConfig,
  LOCALE_ID,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { Sessao } from './core/sessao/sessao';
import { sessaoInterceptor } from './core/sessao/sessao.interceptor';

registerLocaleData(localePt);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // XHR em vez de fetch: só ele informa o progresso do envio das fotos
    provideHttpClient(withXhr(), withInterceptors([sessaoInterceptor])),
    { provide: LOCALE_ID, useValue: 'pt-BR' },
    // recupera a sessão antes da primeira rota, para os guards decidirem certo
    provideAppInitializer(() => inject(Sessao).restaurar()),
  ],
};
