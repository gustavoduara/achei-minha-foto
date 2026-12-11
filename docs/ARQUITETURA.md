# Arquitetura

Este documento descreve a arquitetura planejada. Cada parte é construída em uma [fase do plano](PLANO.md); hoje existem a infraestrutura local e a API de contas, eventos e fotos.

## Visão geral

```mermaid
flowchart LR
  Fotografo([Fotógrafo]) --> Web
  Convidado([Convidado]) --> Web
  Web[Angular] -->|REST e SignalR| API[API .NET 10]
  API --> PG[(PostgreSQL + pgvector)]
  API --> S3[(MinIO)]
  API -->|publica e consome| Fila[[RabbitMQ]]
  API -->|HTTP interno| IA[FastAPI + InsightFace]
  IA --> PG
  IA --> S3
  API <-->|Pix e webhook| Pagamento[Gateway de pagamento]
```

## Componentes

| Componente | Responsabilidade |
|---|---|
| Angular | Painel do fotógrafo e página pública do evento |
| API | Autenticação, regras de negócio, upload, pedidos e progresso em tempo real |
| Serviço de IA | Detectar rostos, gerar embeddings e buscar por similaridade; não é exposto à internet |
| PostgreSQL | Dados da aplicação e, em um schema separado, os embeddings |
| MinIO | Originais, miniaturas e versões com marca d'água, todos privados |
| RabbitMQ | Indexação assíncrona, com retentativas e dead-letter queue |

## Camadas da API

```mermaid
flowchart TD
  Api --> Application
  Api --> Infrastructure
  Infrastructure --> Application
  Application --> Domain
```

O domínio não depende de framework, banco ou serviço externo.

## Fluxo de indexação

O banco é a fonte da verdade: a foto nasce `Pendente` na mesma transação que a registra, e a fila só carrega o aviso. Se o aviso se perder, uma varredura a cada minuto recoloca na fila as fotos paradas. Detalhes e alternativas descartadas no [ADR 16](adr/0016-fila-de-indexacao.md).

```mermaid
sequenceDiagram
  participant F as Fotógrafo
  participant A as API
  participant S as MinIO
  participant Q as RabbitMQ
  participant I as Serviço de IA
  F->>A: envia lote de fotos
  A->>S: grava original, miniatura e marca d'água
  A->>A: grava a foto como Pendente
  A->>Q: publica uma mensagem por foto
  Q->>A: entrega ao consumidor (ack só no fim)
  A->>A: marca Processando
  A-->>F: progresso via SignalR
  A->>S: baixa o original
  A->>I: envia a imagem para indexar
  I->>I: grava os embeddings no schema ia
  I-->>A: quantidade de rostos
  A->>A: marca Indexada
  A-->>F: progresso via SignalR
```

### Estados da foto

```mermaid
stateDiagram-v2
  [*] --> Pendente
  Pendente --> Processando
  Processando --> Indexada
  Processando --> Falhou: falha permanente ou tentativas esgotadas
  Falhou --> Pendente: reprocessar
  Processando --> Pendente: varredura (processo caiu)
```

### Retentativas e fila de mortas

```mermaid
flowchart LR
  P[indexacao.fotos] -->|falha temporária| E5[espera 5 s]
  P --> E30[espera 30 s]
  P --> E120[espera 2 min]
  E5 -->|TTL vence| P
  E30 -->|TTL vence| P
  E120 -->|TTL vence| P
  P -->|4ª falha ou falha permanente| M[indexacao.mortas]
```

- Falha temporária (IA fora do ar, tempo esgotado, 5xx): espera 5 s, 30 s e 2 min; a quarta falha encerra a foto como `Falhou` e a mensagem vai para `indexacao.mortas` com o motivo.
- Falha permanente (imagem recusada pela IA, original ausente): vai direto para `Falhou`, sem repetir.
- Mensagem ilegível: `nack` sem reenfileirar, cai na fila de mortas pelo dead-letter da fila principal.
- Consumidor idempotente: foto já indexada ou excluída é ignorada; reindexar troca os rostos em vez de duplicá-los.
- O consumidor reconecta sozinho se o broker reiniciar; a conexão do cliente não usa recuperação automática.

### Progresso em tempo real

O hub SignalR `/hubs/progresso` exige login de fotógrafo ou admin. O cliente chama `EntrarNoEvento(eventoId)` (a API confere o dono do evento) e recebe `ProgressoAtualizado` com a foto e o resumo do evento a cada mudança. O token vai em `?access_token=` apenas nesse caminho. O progresso é conveniência: a listagem de fotos mostra sempre o estado verdadeiro.

## Fluxo de busca

```mermaid
sequenceDiagram
  participant C as Convidado
  participant A as API
  participant I as Serviço de IA
  C->>A: código de acesso do evento
  C->>A: aceita o termo de consentimento
  C->>A: envia a selfie
  A->>I: busca restrita ao evento
  Note over I: a selfie fica só em memória
  I-->>A: fotos ordenadas por similaridade
  A-->>C: galeria com marca d'água
```

## Modelo de dados

```mermaid
erDiagram
  USUARIO ||--o{ REFRESH_TOKEN : possui
  USUARIO ||--o{ EVENTO : fotografa
  EVENTO ||--o{ FOTO : contem
  EVENTO ||--o{ PEDIDO : recebe
  EVENTO ||--o{ CONSENTIMENTO_LGPD : registra
  PEDIDO ||--|{ ITEM_PEDIDO : tem
  FOTO ||--o{ ITEM_PEDIDO : vendida_em
```

Os embeddings não aparecem aqui porque pertencem ao schema do serviço de IA.
