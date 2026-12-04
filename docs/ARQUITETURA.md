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

```mermaid
sequenceDiagram
  participant F as Fotógrafo
  participant A as API
  participant S as MinIO
  participant Q as RabbitMQ
  participant I as Serviço de IA
  F->>A: envia lote de fotos
  A->>S: grava original, miniatura e marca d'água
  A->>Q: publica uma mensagem por foto
  Q->>A: entrega ao consumidor
  A->>I: pede a indexação
  I->>S: lê a imagem
  I->>I: grava os embeddings no schema ia
  I-->>A: quantidade de rostos
  A-->>F: progresso via SignalR
```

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
