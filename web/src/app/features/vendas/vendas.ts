import { Component } from '@angular/core';

/** Passa a mostrar os pedidos quando houver pagamento (Fase 8). */
@Component({
  selector: 'app-vendas',
  template: `
    <h1>Vendas</h1>
    <p>Ainda não há vendas. Os pedidos aparecem aqui quando o pagamento das fotos for liberado.</p>
  `,
})
export class Vendas {}
