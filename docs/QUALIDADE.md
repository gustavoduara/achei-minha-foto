# Qualidade e observabilidade

Como testar, medir a cobertura e investigar o que aconteceu. As escolhas estão no
[ADR 21](adr/0021-observabilidade.md).

## Testes

| Onde | Comando | Precisa de |
|---|---|---|
| API | `dotnet test api` | Docker (Testcontainers) |
| Serviço de IA | `pytest` em `ai-service/` | Docker; os testes do modelo real só rodam se o modelo foi baixado |
| Front-end | `npm test` em `web/` | nada |
| Ponta a ponta | `npm run e2e` em `web/` | o ambiente inteiro no ar |

### Ponta a ponta

Três fluxos em um navegador de verdade: o fotógrafo envia e publica, o convidado acha as próprias fotos com
uma selfie, paga por Pix (simulado), baixa o original e a venda aparece no painel. Cada execução cria a própria
conta e o próprio evento.

```bash
python ai-service/avaliacao/baixar_imagens.py hague-01.jpg hague-03.jpg cassada-01.jpg
docker compose up -d --build --wait
cd web
npx playwright install chromium   # só na primeira vez
npm run e2e
```

Os retratos são de domínio público e ficam fora do git. Rodar várias vezes em menos de um minuto pode esbarrar
no limite de requisições.

## Cobertura

```bash
dotnet test api --collect:"XPlat Code Coverage" --results-directory api/cobertura
cd ai-service && pytest --cov=app --cov-report=term-missing
cd web && npm run test:cobertura
```

Medição do fim da Fase 10, em linhas: API 96%, serviço de IA 98%, front-end 92%. Na API o número exclui as
migrations; a medição não é um critério que bloqueia o PR.

No GitHub Actions, os jobs `api`, `ia` e `web` medem a cobertura em todo PR: o total aparece no resumo da
execução e o relatório completo fica como artefato por 7 dias.

## Seguindo uma operação nos logs

A API e o serviço de IA escrevem uma linha JSON por evento. Toda resposta da API traz `X-Correlation-Id`, que
acompanha a fila de indexação e as chamadas à IA. Para ver tudo o que aconteceu com uma requisição:

```bash
docker compose logs api ia | grep <correlation-id>
```

O cliente pode escolher o id (de 8 a 64 caracteres entre letras, números, `.`, `_` e `-`), o que ajuda a
reproduzir um problema.

## Saúde

| Rota | Responde | Significado |
|---|---|---|
| `/saude/viva` | API e IA | o processo está de pé |
| `/saude/pronta` | API | `Healthy`; `Degraded` sem fila ou sem IA (200); `Unhealthy` sem banco ou armazenamento (503) |
| `/saude/pronta` | IA | modelo carregado e banco acessível, ou 503 |

## Traces e métricas

Desligados por padrão. Para enviar a um coletor OTLP, defina no `.env`:

```
OTEL_EXPORTER_OTLP_ENDPOINT=http://endereco-do-coletor:4317
```

São exportados os traces de HTTP, banco e fila, as métricas do .NET e os contadores
`acheiminhafoto.fotos.processadas`, `acheiminhafoto.buscas` e `acheiminhafoto.pedidos.pagos`. O serviço de IA
não exporta traces: a ligação com ele é pelo correlation id.
