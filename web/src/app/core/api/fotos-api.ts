import { HttpClient, HttpEvent } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { EnvioResposta, Foto, Pagina, ResumoDoEvento } from './modelos';

@Injectable({ providedIn: 'root' })
export class FotosApi {
  private readonly http = inject(HttpClient);

  /** Um arquivo por requisição (ADR 18): progresso, cancelamento e nova tentativa por foto. */
  enviar(eventoId: string, arquivo: File): Observable<HttpEvent<EnvioResposta>> {
    const corpo = new FormData();
    corpo.append('arquivos', arquivo, arquivo.name);
    return this.http.post<EnvioResposta>(`/api/eventos/${eventoId}/fotos`, corpo, {
      observe: 'events',
      reportProgress: true,
    });
  }

  listar(eventoId: string, pagina: number, tamanho: number): Observable<Pagina<Foto>> {
    return this.http.get<Pagina<Foto>>(`/api/eventos/${eventoId}/fotos`, {
      params: { pagina, tamanho },
    });
  }

  excluir(eventoId: string, fotoId: string): Observable<void> {
    return this.http.delete<void>(`/api/eventos/${eventoId}/fotos/${fotoId}`);
  }

  resumo(eventoId: string): Observable<ResumoDoEvento> {
    return this.http.get<ResumoDoEvento>(`/api/eventos/${eventoId}/processamento`);
  }

  reprocessar(eventoId: string, fotoId: string): Observable<unknown> {
    return this.http.post(`/api/eventos/${eventoId}/fotos/${fotoId}/reprocessar`, null);
  }

  reprocessarFalhas(eventoId: string): Observable<unknown> {
    return this.http.post(`/api/eventos/${eventoId}/processamento/reprocessar`, null);
  }
}
