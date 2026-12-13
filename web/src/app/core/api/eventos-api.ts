import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Evento, EventoRequest, Pagina } from './modelos';

@Injectable({ providedIn: 'root' })
export class EventosApi {
  private readonly http = inject(HttpClient);

  listar(pagina: number, tamanho: number): Observable<Pagina<Evento>> {
    return this.http.get<Pagina<Evento>>('/api/eventos', { params: { pagina, tamanho } });
  }

  obter(id: string): Observable<Evento> {
    return this.http.get<Evento>(`/api/eventos/${id}`);
  }

  criar(dados: EventoRequest): Observable<Evento> {
    return this.http.post<Evento>('/api/eventos', dados);
  }

  atualizar(id: string, dados: EventoRequest): Observable<Evento> {
    return this.http.put<Evento>(`/api/eventos/${id}`, dados);
  }

  publicar(id: string): Observable<Evento> {
    return this.http.post<Evento>(`/api/eventos/${id}/publicar`, null);
  }

  encerrar(id: string): Observable<Evento> {
    return this.http.post<Evento>(`/api/eventos/${id}/encerrar`, null);
  }

  excluir(id: string): Observable<void> {
    return this.http.delete<void>(`/api/eventos/${id}`);
  }
}
