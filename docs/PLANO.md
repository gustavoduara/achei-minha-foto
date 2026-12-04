# Plano de construção: Achei Minha Foto

> Situação: **aprovado em 04/12/2026**.
> Data do plano: 04/12/2026.

## 1. O produto em uma frase

O fotógrafo publica as fotos de um evento; o convidado abre o link ou QR code, dá consentimento, tira uma selfie, vê as fotos em que aparece e compra por Pix as que quiser em alta resolução.

## 2. Decisões que precisam da sua aprovação

Estes pontos mudam o pedido original ou têm consequência que você precisa conhecer.

| # | Tema | O que acontece | Proposta |
|---|------|----------------|----------|
| D1 | .NET 8 | O suporte do .NET 8 acabou em 10/11/2026. Nesta máquina só há o SDK 10. | Usar **.NET 10 LTS** (suporte até 11/2028), mesma arquitetura. |
| D2 | MinIO | A edição comunitária foi arquivada em 04/2026 e não publica mais imagens oficiais desde o fim de 2025. | Continuar com MinIO pela imagem mantida pela Chainguard, fixada por digest (confirmar na Fase 0). O código usa só a API S3, então trocar o servidor não muda a aplicação. |
| D3 | Modelo de IA | O código do InsightFace é MIT, mas os modelos prontos (`buffalo_l`) são **somente para pesquisa não comercial**. | Usar no portfólio, declarar isso no README e isolar o modelo atrás de uma interface. Alternativa com licença livre e precisão menor: YuNet + SFace. |
| D4 | Pagamento | O webhook do Mercado Pago exige conta de desenvolvedor e URL pública. | Interface `IGatewayPagamento` com um provedor **simulado** (roda sem conta e no CI) e um adaptador do **Mercado Pago sandbox**. |
| D5 | MediatR e afins | MediatR, MassTransit v9 e FluentAssertions passaram a ter licença comercial. | Casos de uso como classes simples, `RabbitMQ.Client` direto e asserções do xUnit. |
| D6 | CI e Docker | Deixar tudo para a Fase 10 faz o projeto passar meses sem verificação automática. | CI mínimo na Fase 0 e um Dockerfile quando cada serviço nascer. A Fase 10 completa e otimiza. |

## 3. Decisões padrão (cada uma vira um ADR)

- **Front-end:** Angular 22, standalone components, signals e RxJS, Angular Material.
- **Idioma:** domínio e commits em português (`Evento`, `Foto`, `Pedido`); sufixos técnicos em inglês (`Repository`, `Controller`).
- **Commits:** Conventional Commits em português, minúsculas.
- **Worker:** `BackgroundService` dentro da API, o que simplifica o SignalR. Separar em outro processo fica no roadmap.
- **Fila:** RabbitMQ.
- **Embeddings:** o serviço de IA é dono do schema `ia` no PostgreSQL; a API nunca lê vetores.
- **Busca:** exata, filtrada por evento. Um evento tem poucos milhares de rostos, e índice aproximado com filtro perde resultados.
- **Retenção:** embeddings apagados 30 dias após o evento (configurável). A selfie fica só em memória.
- **Preço:** o fotógrafo define o preço por foto de cada evento. Sem comissão ou repasse.
- **Portas:** web 4200, API 5080, IA 8000. A 5174 fica livre para o seu outro servidor.

## 4. Arquitetura resumida

```mermaid
flowchart LR
  F[Angular<br/>fotógrafo e convidado] -->|REST + SignalR| API[API .NET 10]
  API --> PG[(PostgreSQL + pgvector)]
  API --> S3[(MinIO)]
  API -->|publica| Q[[RabbitMQ + DLQ]]
  Q -->|consome| API
  API -->|HTTP interno| IA[FastAPI + InsightFace]
  IA --> PG
  IA --> S3
  API <-->|Pix e webhook| MP[Gateway de pagamento]
```

```
AcheiMinhaFoto/
├── api/          Domain, Application, Infrastructure, Api e testes
├── web/          Angular
├── ai-service/   FastAPI, pytest e avaliação de precisão
├── docs/         ARQUITETURA, adr/, LGPD, PRECISAO, CASE_STUDY
├── infra/        docker-compose e scripts
└── .github/      workflows
```

## 5. Fases

Cada fase tem sua branch, termina com merge `--no-ff` na `main`, tag e push. A estimativa é de commits de trabalho real; não vou fatiar artificialmente para inflar o número.

### Fase 0: fundação — `feature/fase-01-base` — v0.1.0 — 20 a 25 commits

- `.gitignore`, `.gitattributes`, `.editorconfig`, LICENSE (MIT), README inicial
- Estrutura do monorepo
- docker-compose: PostgreSQL+pgvector, MinIO e criação dos buckets, RabbitMQ, health checks, `.env.example`
- `docs/ARQUITETURA.md` e ADRs iniciais
- CI mínimo

**Pronto quando:** `docker compose up` deixa os três serviços saudáveis em uma cópia limpa.

### Fase 1: API base — `feature/fase-02-api` — v0.2.0 — 70 a 85 commits

- Solução e projetos da Clean Architecture
- Entidades `Usuario`, `Evento`, `Foto`, `Pedido`, `ItemPedido`, `ConsentimentoLGPD`, `RefreshToken`, com regras e testes
- EF Core, mapeamentos, migrations e repositórios
- Cadastro, login, JWT, refresh token com rotação e revogação, perfis Admin, Fotografo e Convidado
- CRUD de eventos com dono e código de acesso
- ProblemDetails, FluentValidation, Serilog, Swagger
- Testes unitários e de integração (`WebApplicationFactory` com PostgreSQL real via Testcontainers)

**Pronto quando:** um fotógrafo se cadastra, entra e gerencia só os próprios eventos pelo Swagger.

### Fase 2: upload e armazenamento — `feature/fase-03-upload` — v0.3.0 — 30 a 38 commits

- Cliente S3 atrás de uma interface
- Upload em lote com validação de tamanho, quantidade e **conteúdo real** do arquivo, não só a extensão
- Miniatura, marca d'água, correção de orientação e remoção de EXIF (inclui GPS) nas versões públicas
- URLs assinadas com expiração; originais nunca públicos

**Pronto quando:** um lote vira original, miniatura e marca d'água no MinIO.

### Fase 3: serviço de IA — `feature/fase-04-ia` — v0.4.0 — 35 a 42 commits

- FastAPI, configuração, health check, Dockerfile com o modelo
- Detecção, embeddings, tabela pgvector
- `POST /indexar` (idempotente), `POST /buscar` (limiar configurável), exclusão por evento
- Autenticação entre serviços; serviço sem porta pública
- pytest e script de avaliação (precisão, revocação, falsos positivos por limiar)
- Fonte e licença das imagens de exemplo documentadas; imagens baixadas por script, fora do git

**Pronto quando:** uma selfie devolve as fotos certas e há um relatório com números.

### Fase 4: processamento assíncrono — `feature/fase-05-fila` — v0.5.0 — 25 a 32 commits

- Publicação ao concluir o upload e consumidor idempotente
- Retentativas com espera crescente, dead-letter queue e reprocessamento
- Estados da foto (pendente, processando, indexada, falhou)
- Hub SignalR autenticado, com um grupo por evento
- Testes de integração, inclusive com a IA fora do ar

**Pronto quando:** o progresso aparece em tempo real e nenhuma foto se perde se a IA cair.

### Fase 5: LGPD e segurança — `feature/fase-06-lgpd` — v0.6.0 — 28 a 35 commits

- Consentimento registrado antes da selfie (versão do termo, finalidade, data), obrigatório na busca
- Endpoint de busca isolado por evento e código de acesso
- Job de exclusão de embeddings após o evento, com registro de auditoria
- Pedido de exclusão pelo titular e revogação do consentimento
- Rate limiting, cabeçalhos de segurança, CORS, revisão de segredos
- Política de privacidade (rascunho técnico)

**Pronto quando:** há teste provando que não se busca sem consentimento nem entre eventos.

### Fase 6: front do fotógrafo — `feature/fase-07-web-fotografo` — v0.7.0 — 50 a 60 commits

- Base Angular, tema, layout, lint e testes
- Login, interceptors (token, refresh, erros) e guards
- Lista, criação e edição de eventos
- Upload em lote com progresso, cancelamento e nova tentativa
- Status da indexação via SignalR, link e QR code
- Tela de vendas (ligada a dados reais na Fase 8)

**Pronto quando:** o fotógrafo faz tudo pela interface, também no celular.

### Fase 7: front público — `feature/fase-08-web-publico` — v0.8.0 — 45 a 55 commits

- Página do evento por link ou QR
- Consentimento, câmera (com alternativa de enviar arquivo e tratamento de permissão negada)
- Galeria com marca d'água, estados vazio e de erro, carrinho e checkout
- Layout a partir de 360 px, acessibilidade

**Pronto quando:** o fluxo vai do QR ao carrinho em um celular.

### Fase 8: pagamento e entrega — `feature/fase-09-pagamento` — v0.9.0 — 25 a 32 commits

- Pedido com preço calculado no servidor
- Provedor simulado e adaptador Mercado Pago (Pix copia e cola e QR)
- Webhook com assinatura validada, idempotente e conferindo o status no provedor
- Download em alta por link expirável; relatório de vendas

**Pronto quando:** pagamento confirmado libera o download, e webhook falso ou repetido não.

### Fase 9: qualidade e observabilidade — `feature/fase-10-qualidade` — v0.10.0 — 35 a 42 commits

- Relatório de cobertura nos três projetos e testes nas lacunas
- Playwright nos fluxos do fotógrafo, do convidado e do pagamento
- Logs estruturados com correlation id entre API, fila e IA
- Health checks de liveness e readiness, métricas com OpenTelemetry

**Pronto quando:** os E2E passam do zero e uma requisição é rastreável de ponta a ponta.

### Fase 10: DevOps, documentação e auditoria — `feature/fase-11-entrega` — v1.0.0 — 25 a 32 commits (mais correções da auditoria)

- GitHub Actions completo: build, testes, lint e cobertura em todo PR
- Dockerfiles multi-stage sem root e compose de produção de exemplo
- README com prints e GIF, `CASE_STUDY.md`, `LGPD.md`, `PRECISAO.md`, `CONTRIBUTING.md`
- Auditoria independente (bugs, segurança, LGPD, code smells), correções e checklist "pronto para portfólio"

**Total estimado: cerca de 390 a 480 commits**, mais os merges.

## 6. Regras de trabalho

- Build e testes da parte alterada passam antes de cada commit; interface também é conferida no navegador. Push em seguida.
- **Somente você como autor.** Sem `Co-Authored-By`, sem "Generated with", sem menção a assistente em commits, issues, PRs ou arquivos. Autor e lista de contribuidores conferidos no GitHub após o primeiro push e ao fim de cada fase.
- Datas dos commits são as reais; o histórico não é reescrito.
- Nunca entram no git: segredos, `bin/`, `obj/`, `node_modules/`, modelos de IA, fotos reais.
- Uma issue por fase, referenciada nos commits.
- Ao fim de cada fase: resumo (feito, como testar, pendências) e os pontos que você deve saber explicar em entrevista.

## 7. O que depende de você

| Quando | Ação |
|--------|------|
| Antes da Fase 0 | Abrir o Docker Desktop (o serviço não está rodando agora). |
| Antes da Fase 0 | Instalar o GitHub CLI e entrar na sua conta (comandos abaixo). |
| Antes da Fase 0 | Escolher repositório público ou privado (nome sugerido: `achei-minha-foto`). |
| Antes da Fase 0 | Se não quiser seu e-mail pessoal visível nos commits, informar o e-mail `noreply` do GitHub. |
| Fase 3 | Autorizar o download do modelo e das imagens de avaliação. |
| Fase 8 | Criar a conta de desenvolvedor do Mercado Pago e pôr as chaves de teste no `.env`. |

```powershell
winget install --id GitHub.cli
```

```powershell
gh auth login
```

Já verificado: Git 2.56, Node 24.22, npm 11, Python 3.12, Docker 29 com Compose 5, SDK .NET 10 e 371 GB livres.

## 8. Riscos e limitações conhecidas

- **Biometria de terceiros:** indexar as fotos gera dados biométricos de **todas** as pessoas que aparecem, inclusive quem nunca abriu o site. O consentimento da selfie não cobre essas pessoas. O sistema terá retenção curta, pedido de exclusão e declaração de responsabilidade do fotógrafo, mas um uso real exigiria revisão jurídica, principalmente com menores.
- **Selfie de outra pessoa:** sem detecção de vivacidade, alguém com o código do evento pode enviar a foto de outro convidado. O limite de tentativas reduz o abuso, mas não resolve.
- **Precisão:** os números virão de um conjunto pequeno de imagens e não valem como garantia para eventos reais.
- **Desempenho:** a IA roda em CPU; lotes grandes serão lentos.
- **Pix em sandbox:** o ambiente de teste do Mercado Pago é limitado para Pix; os detalhes serão confirmados na documentação atual na Fase 8.
