# Achei Minha Foto

Plataforma em que fotógrafos publicam as fotos de um evento e os convidados encontram as próprias fotos enviando uma selfie.

[![ci](https://github.com/gustavoduara/achei-minha-foto/actions/workflows/ci.yml/badge.svg)](https://github.com/gustavoduara/achei-minha-foto/actions/workflows/ci.yml)

> Projeto em construção, desenvolvido em fases. Já existem a infraestrutura local e a API: contas, sessão, eventos envio de fotos com marca d'água, indexação facial em segundo plano e progresso em tempo real.

## Stack planejada

| Parte | Tecnologias |
|---|---|
| API | .NET 10, Clean Architecture, EF Core, SignalR |
| Front-end | Angular 22, Angular Material |
| IA | Python, FastAPI, InsightFace |
| Dados | PostgreSQL com pgvector, MinIO, RabbitMQ |
| Infra | Docker Compose, GitHub Actions |

## Como rodar

Requisito: Docker com Compose.

```bash
cp .env.example .env
docker compose up -d --build
```

No PowerShell, use `Copy-Item .env.example .env` no primeiro comando.

| Serviço | Endereço |
|---|---|
| Painel do fotógrafo | <http://localhost:8088> |
| API (Swagger) | <http://localhost:5080/swagger> |
| Serviço de IA (saúde) | <http://localhost:8000/saude/pronta> |
| PostgreSQL | `localhost:5432` |
| MinIO (API / console) | `localhost:9000` / <http://localhost:9001> |
| RabbitMQ (AMQP / painel) | `localhost:5672` / <http://localhost:15672> |

Usuários e senhas são os definidos no seu `.env`. Para ter um administrador, preencha `ADMIN_EMAIL` e `ADMIN_SENHA` antes de subir. Se você já tinha um `.env`, copie as variáveis novas do `.env.example`. Para apagar também os dados: `docker compose down -v`.

Para conferir o ambiente automaticamente (Git Bash, Linux ou macOS):

```bash
bash infra/scripts/verificar-ambiente.sh
```

## Andamento

- [x] Fase 0: fundação
- [x] Fase 1: API base
- [x] Fase 2: upload e armazenamento
- [x] Fase 3: serviço de IA ([precisão medida](docs/PRECISAO.md))
- [x] Fase 4: processamento assíncrono (fila, retentativas, fila de mortas e progresso em tempo real)
- [x] Fase 5: LGPD e segurança ([política e tratamento de dados](docs/LGPD.md))
- [x] Fase 6: [front-end do fotógrafo](web/README.md)
- [x] Fase 7: front-end público (página do convidado em `/e/{código}`)
- [x] Fase 8: pagamento (Pix) e entrega por link temporário ([decisões](docs/adr/0020-pedido-pagamento-e-entrega.md))
- [x] Fase 9: [qualidade e observabilidade](docs/QUALIDADE.md)
- [ ] Fase 10: DevOps, documentação e auditoria

## Documentação

- [Plano por fases](docs/PLANO.md)
- [API: endpoints, testes e migrations](api/README.md)
- [Front-end: como rodar e organização](web/README.md)
- [Arquitetura](docs/ARQUITETURA.md)
- [Testes, cobertura e observabilidade](docs/QUALIDADE.md)
- [LGPD: dados tratados, direitos e retenção](docs/LGPD.md)
- [Decisões de arquitetura](docs/adr/README.md)

## Aviso sobre o modelo de IA

Os modelos prontos do InsightFace são liberados somente para pesquisa não comercial. Este é um projeto de portfólio, sem uso comercial ([ADR 8](docs/adr/0008-modelos-insightface.md)).

## Licença

O código está sob a [licença MIT](LICENSE). Modelos e serviços de terceiros têm licenças próprias.
