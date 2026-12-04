# 05. RabbitMQ como fila

- Situação: aceita
- Data: 2026-12-04

## Contexto

A indexação é lenta e precisa de retentativas e de um destino para mensagens que falham.

## Decisão

Usar RabbitMQ, que tem confirmação de entrega e dead-letter exchange nativas. Redis foi descartado por exigir montar essas garantias na aplicação.

## Consequências

Um serviço a mais para operar.
