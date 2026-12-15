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

## Fluxo de pagamento e entrega

O servidor é a única fonte do preço e do status. O aviso do provedor só diz qual pagamento mudou; antes de liberar, a API relê o pagamento no provedor. Decisões e alternativas no [ADR 20](adr/0020-pedido-pagamento-e-entrega.md).

```mermaid
sequenceDiagram
  participant C as Convidado
  participant A as API
  participant G as Provedor de pagamento
  participant S as MinIO
  C->>A: escolhe fotos e e-mail (com o comprovante do consentimento)
  A->>A: preço vem do evento; grava o pedido
  A->>G: cria a cobrança Pix
  A-->>C: token do pedido (uma vez) e Pix copia e cola
  C->>G: paga no app do banco
  G->>A: webhook assinado (qual pagamento mudou)
  A->>A: confere a assinatura
  A->>G: relê status e valor
  A->>A: aprovado e valor igual ao total: marca Pago (idempotente)
  C->>A: consulta o pedido com o token
  A->>S: gera URLs de 10 min dos originais
  A-->>C: links de download
```

```mermaid
stateDiagram-v2
  [*] --> AguardandoPagamento
  AguardandoPagamento --> Pago: provedor aprovou e o valor confere
  AguardandoPagamento --> Cancelado: recusado, ou vencido e não pago
```

## Fluxo de busca

A busca é pública, mas só funciona com o consentimento do convidado e é isolada por evento. O `eventoId` que chega à IA sai do banco (pelo código de acesso), nunca do cliente, e as fotos devolvidas são conferidas contra o evento antes de responder. Detalhes no [ADR 17](adr/0017-lgpd-consentimento-e-retencao.md) e em [LGPD.md](LGPD.md).

```mermaid
sequenceDiagram
  participant C as Convidado
  participant A as API
  participant D as PostgreSQL
  participant I as Serviço de IA
  C->>A: aceita o termo (código de acesso)
  A->>D: grava consentimento (hash do segredo) e auditoria
  A-->>C: comprovante
  C->>A: selfie + X-Consentimento
  A->>D: evento pelo código; consentimento válido para este evento?
  A->>I: eventoId (do banco) + selfie em memória
  I->>I: compara só com os rostos desse evento
  I-->>A: fotos parecidas
  A->>D: mantém só fotos indexadas do evento
  A-->>C: miniaturas e visualizações com marca d'água
```

### Retenção e direitos do titular

```mermaid
flowchart LR
  J[Job a cada hora] -->|data + retenção venceu| X[Apaga rostos do evento na IA]
  X --> M[Marca BiometriaExcluidaEm: busca fecha]
  M --> L[Auditoria: tipo, evento, quantidade]
  T[Titular] -->|selfie + comprovante| E[IA apaga só rostos parecidos]
  E --> R[Revoga consentimento + auditoria]
```

## Front-end do fotógrafo

```mermaid
flowchart LR
    N[Navegador] -->|arquivos estáticos| W[nginx]
    N -->|/api e /hubs| W
    W -->|repassa| A[API]
    N -->|miniaturas por URL temporária| M[(MinIO)]
```

O convidado usa as rotas `/api/publico`, sem token: o comprovante do consentimento vai no cabeçalho
(ADR 19). O navegador fala com um só endereço, então não há CORS (ADR 18). O token de acesso fica em memória;
a conexão em tempo real renova o token antes de reconectar e busca na API o que perdeu enquanto
esteve fora.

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
