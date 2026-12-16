import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Vendas } from './modelos';

@Injectable({ providedIn: 'root' })
export class VendasApi {
  private readonly http = inject(HttpClient);

  resumir(pagina: number, tamanho: number): Observable<Vendas> {
    return this.http.get<Vendas>('/api/vendas', { params: { pagina, tamanho } });
  }
}
