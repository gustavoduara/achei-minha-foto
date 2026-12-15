import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Busca, Consentimento, EventoPublico, Exclusao, Pedido, PedidoCriado } from './modelos';

/** Rotas do convidado: sem login, com o comprovante do consentimento no cabeçalho. */
@Injectable({ providedIn: 'root' })
export class PublicoApi {
  private readonly http = inject(HttpClient);

  evento(codigo: string): Observable<EventoPublico> {
    return this.http.get<EventoPublico>(`/api/publico/eventos/${codigo}`);
  }

  consentir(codigo: string): Observable<Consentimento> {
    return this.http.post<Consentimento>(`/api/publico/eventos/${codigo}/consentimentos`, null);
  }

  buscar(codigo: string, selfie: Blob, comprovante: string): Observable<Busca> {
    return this.http.post<Busca>(`/api/publico/eventos/${codigo}/busca`, corpo(selfie), {
      headers: cabecalho(comprovante),
    });
  }

  excluirMeusRostos(codigo: string, selfie: Blob, comprovante: string): Observable<Exclusao> {
    return this.http.post<Exclusao>(`/api/publico/eventos/${codigo}/exclusao`, corpo(selfie), {
      headers: cabecalho(comprovante),
    });
  }

  criarPedido(
    codigo: string,
    fotoIds: string[],
    email: string,
    comprovante: string,
  ): Observable<PedidoCriado> {
    return this.http.post<PedidoCriado>(
      `/api/publico/eventos/${codigo}/pedidos`,
      { fotoIds, email },
      { headers: cabecalho(comprovante) },
    );
  }

  pedido(id: string, token: string): Observable<Pedido> {
    return this.http.get<Pedido>(`/api/publico/pedidos/${id}`, { headers: doPedido(token) });
  }

  /** Pergunta ao provedor se o Pix foi pago, para quando o aviso não chegou. */
  conferirPedido(id: string, token: string): Observable<Pedido> {
    return this.http.post<Pedido>(`/api/publico/pedidos/${id}/conferencia`, null, {
      headers: doPedido(token),
    });
  }

  /** Só existe com o provedor simulado. */
  simularPagamento(id: string, token: string): Observable<Pedido> {
    return this.http.post<Pedido>(`/api/publico/pedidos/${id}/simulacao`, null, {
      headers: doPedido(token),
    });
  }

  revogar(comprovante: string): Observable<void> {
    return this.http.delete<void>('/api/publico/consentimentos', {
      headers: cabecalho(comprovante),
    });
  }
}

function corpo(selfie: Blob): FormData {
  const form = new FormData();
  form.append('selfie', selfie, 'selfie.jpg');
  return form;
}

function doPedido(token: string): HttpHeaders {
  return new HttpHeaders({ 'X-Pedido': token });
}

function cabecalho(comprovante: string): HttpHeaders {
  return new HttpHeaders({ 'X-Consentimento': comprovante });
}
