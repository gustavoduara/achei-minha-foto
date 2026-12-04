# 09. Gateway de pagamento atrás de uma interface

- Situação: aceita
- Data: 2026-12-04

## Contexto

O webhook do Mercado Pago depende de conta de desenvolvedor e de uma URL pública.

## Decisão

Definir uma interface de gateway com um provedor simulado, usado por padrão e no CI, e um adaptador para o sandbox do Mercado Pago.

## Consequências

Qualquer pessoa roda o fluxo completo sem criar contas. O adaptador real precisa ser testado à parte.
