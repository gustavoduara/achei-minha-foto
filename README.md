# Achei Minha Foto

Fotógrafos publicam as fotos de um evento; cada convidado encontra as próprias fotos enviando uma selfie e
compra as que quiser por Pix.

[![ci](https://github.com/gustavoduara/achei-minha-foto/actions/workflows/ci.yml/badge.svg)](https://github.com/gustavoduara/achei-minha-foto/actions/workflows/ci.yml)

Projeto de portfólio, sem operação comercial. O pagamento roda com um provedor simulado e o modelo de
reconhecimento é liberado só para uso não comercial.

<p align="center">
  <img src="docs/imagens/fluxo-do-convidado.gif" width="300" alt="Convidado aceita o termo, envia a selfie, acha as fotos e paga" />
</p>

| Painel do fotógrafo | Vendas |
|---|---|
| ![Evento publicado, com QR code e fotos indexadas](docs/imagens/painel-do-evento.jpg) | ![Receita e pedidos pagos](docs/imagens/painel-vendas.jpg) |

| Termo | Fotos encontradas | Pix |
|---|---|---|
| ![Termo de consentimento](docs/imagens/convidado-termo.jpg) | ![Fotos com marca d'água](docs/imagens/convidado-resultado.jpg) | ![Cobrança Pix](docs/imagens/convidado-pix.jpg) |

Os retratos das imagens são de astronautas da NASA, em domínio público.

## O que há de interessante no código

- **Indexação assíncrona que não perde foto**: fila com retentativas, fila de mortas, varredura de recuperação
  e progresso ao vivo por SignalR.
- **Privacidade no desenho**: consentimento por evento, selfie só em memória, busca isolada por evento e
  exclusão automática dos rostos.
- **Pagamento que não confia no aviso**: o webhook só avisa; o status e o valor vêm da consulta ao provedor.
- **Testes em quatro níveis**: unidade, integração com contêineres reais, IA com pgvector e ponta a ponta no
  navegador, todos no CI.
- **21 decisões registradas** em [ADRs](docs/adr/README.md), com o que foi descartado.

A história completa, com os erros encontrados pelo caminho, está no [estudo de caso](docs/CASE_STUDY.md).

## Stack

| Parte | Tecnologias |
|---|---|
| API | .NET 10, Clean Architecture, EF Core, SignalR, Serilog, OpenTelemetry |
| Front-end | Angular 22, Angular Material |
| IA | Python, FastAPI, InsightFace |
| Dados | PostgreSQL com pgvector, MinIO, RabbitMQ |
| Infra | Docker Compose, GitHub Actions |

## Como rodar

Requisito: Docker com Compose.

```bash
cp .env.example .env
docker compose up -d --build --wait
```

No PowerShell, use `Copy-Item .env.example .env` no primeiro comando. A primeira subida baixa o modelo de
reconhecimento (cerca de 290 MB) e demora alguns minutos.

| Serviço | Endereço |
|---|---|
| Painel do fotógrafo | <http://localhost:8088> |
| API (Swagger) | <http://localhost:5080/swagger> |
| Serviço de IA (saúde) | <http://localhost:8000/saude/pronta> |
| PostgreSQL | `localhost:5432` |
| MinIO (API / console) | `localhost:9000` / <http://localhost:9001> |
| RabbitMQ (AMQP / painel) | `localhost:5672` / <http://localhost:15672> |

Usuários e senhas são os definidos no seu `.env`. Para ter um administrador, preencha `ADMIN_EMAIL` e
`ADMIN_SENHA` antes de subir. Para apagar também os dados: `docker compose down -v`.

Para conferir o ambiente automaticamente (Git Bash, Linux ou macOS):

```bash
bash infra/scripts/verificar-ambiente.sh
```

## Documentação

- [Estudo de caso](docs/CASE_STUDY.md)
- [Arquitetura](docs/ARQUITETURA.md) e [decisões](docs/adr/README.md)
- [API](api/README.md) e [front-end](web/README.md)
- [Testes, cobertura e observabilidade](docs/QUALIDADE.md)
- [Precisão do reconhecimento](docs/PRECISAO.md)
- [LGPD](docs/LGPD.md)
- [Auditoria e checklist](docs/AUDITORIA.md)
- [Produção](docs/PRODUCAO.md)
- [Como contribuir](CONTRIBUTING.md)

## Aviso sobre o modelo de IA

Os modelos prontos do InsightFace são liberados somente para pesquisa não comercial
([ADR 8](docs/adr/0008-modelos-insightface.md)).

## Licença

O código está sob a [licença MIT](LICENSE). Modelos e serviços de terceiros têm licenças próprias.
