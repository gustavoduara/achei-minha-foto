# 01. Um único repositório

- Situação: aceita
- Data: 2026-12-04

## Contexto

API, front-end e serviço de IA evoluem juntos e são avaliados como um só projeto.

## Decisão

Manter tudo em um repositório, com uma pasta por aplicação (`api`, `web`, `ai-service`) e outra para infraestrutura (`infra`).

## Consequências

Uma mudança que atravessa as aplicações fica em um só histórico. O CI precisará filtrar por pasta quando ficar lento.
