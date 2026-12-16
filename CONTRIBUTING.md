# Como contribuir

## Antes de começar

Suba o ambiente como no [README](README.md). Para desenvolver: SDK do .NET 10, Node 24, Python 3.12 e Docker.

## Fluxo

1. Uma issue por assunto e uma branch a partir da `main`.
2. Commits pequenos no padrão [Conventional Commits](https://www.conventionalcommits.org/pt-br/), em português,
   minúsculo, título de até 72 caracteres e a issue no fim: `fix(api): ... (#12)`.
3. Pull request com os testes da parte alterada passando.

## Conferências

| Parte | Comandos |
|---|---|
| API | `dotnet format api --verify-no-changes` e `dotnet test api` |
| IA (em `ai-service/`) | `ruff check .`, `ruff format --check .` e `pytest` |
| Front (em `web/`) | `npm run lint`, `npx prettier --check "src/**/*.{ts,html,scss}"` e `npm test` |
| Ponta a ponta | `npm run e2e` em `web/` ([como preparar](docs/QUALIDADE.md)) |

## Convenções

- Domínio em português, termos técnicos em inglês ([ADR 11](docs/adr/0011-idioma.md)).
- Decisão com alternativa razoável vira um [ADR](docs/adr/README.md).
- Nunca no repositório: segredos, fotos de pessoas reais, modelos e outros binários grandes.
