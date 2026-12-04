# 06. Worker dentro do processo da API

- Situação: aceita
- Data: 2026-12-04

## Contexto

O consumidor da fila precisa avisar o navegador sobre o progresso via SignalR.

## Decisão

Rodar o consumidor como `BackgroundService` na própria API.

## Consequências

Não é preciso um backplane para o SignalR. Em compensação, API e worker não escalam separadamente; separá-los fica no roadmap.
