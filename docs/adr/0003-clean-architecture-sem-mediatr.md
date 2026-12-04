# 03. Clean Architecture sem MediatR

- Situação: aceita
- Data: 2026-12-04

## Contexto

A API precisa separar regras de negócio de detalhes externos. MediatR, MassTransit v9 e FluentAssertions passaram a ter licença comercial.

## Decisão

Quatro camadas (Domain, Application, Infrastructure, Api). Casos de uso são classes injetadas direto, a fila usa `RabbitMQ.Client` e os testes usam as asserções do xUnit.

## Consequências

Menos dependências e menos indireção, ao custo de escrever à mão o que essas bibliotecas fariam.
