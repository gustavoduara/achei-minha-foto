# API

.NET 10 com Clean Architecture.

| Projeto | Conteúdo |
|---|---|
| `src/AcheiMinhaFoto.Domain` | Entidades e regras de negócio, sem dependências |
| `src/AcheiMinhaFoto.Application` | Casos de uso, validações e contratos |
| `src/AcheiMinhaFoto.Infrastructure` | EF Core, repositórios, senha e tokens |
| `src/AcheiMinhaFoto.Api` | Controllers, autenticação, erros, logs e Swagger |
| `tests/` | Testes unitários e de integração (xUnit) |

## Endpoints

| Método e rota | Descrição |
|---|---|
| `POST /api/auth/cadastro` | Conta de fotógrafo ou convidado |
| `POST /api/auth/login` | Entrar |
| `POST /api/auth/refresh` | Renovar a sessão |
| `POST /api/auth/logout` | Revogar o refresh token |
| `GET /api/auth/eu` | Usuário autenticado |
| `GET, POST /api/eventos` | Listar e criar eventos |
| `GET, PUT, DELETE /api/eventos/{id}` | Consultar, alterar e excluir rascunho |
| `POST /api/eventos/{id}/publicar` | Abrir aos convidados |
| `POST /api/eventos/{id}/encerrar` | Encerrar |
| `GET /saude/viva`, `GET /saude/pronta` | Health checks |

Um evento de outro fotógrafo responde `404`. Erros seguem o formato ProblemDetails (RFC 9457).

## Testes

Os testes de integração criam um PostgreSQL descartável, então o Docker precisa estar aberto. Na raiz do repositório:

```bash
dotnet test api
```

## Rodar fora do Docker

Requer o SDK do .NET 10. Suba só o banco e informe a conexão e a chave pelos segredos de usuário do .NET:

```bash
docker compose up -d postgres
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Database=acheiminhafoto;Username=achei;Password=SUA_SENHA" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Jwt:Chave" "UM_SEGREDO_COM_32_OU_MAIS_CARACTERES" --project api/src/AcheiMinhaFoto.Api
dotnet run --project api/src/AcheiMinhaFoto.Api
```

## Migrations

```bash
cd api
dotnet tool restore
dotnet ef migrations add NomeDaMigration -p src/AcheiMinhaFoto.Infrastructure -s src/AcheiMinhaFoto.Api -o Persistencia/Migrations
```
