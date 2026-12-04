# API

.NET 10 com Clean Architecture.

| Projeto | Conteúdo |
|---|---|
| `src/AcheiMinhaFoto.Domain` | Entidades e regras de negócio, sem dependências |
| `src/AcheiMinhaFoto.Application` | Casos de uso, validações e contratos |
| `src/AcheiMinhaFoto.Infrastructure` | EF Core, repositórios, armazenamento S3, imagens, senha e tokens |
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
| `POST /api/eventos/{id}/fotos` | Enviar um lote (campo `arquivos`) |
| `GET /api/eventos/{id}/fotos` | Listar com URLs temporárias |
| `GET /api/eventos/{id}/fotos/{fotoId}/original` | URL temporária do original |
| `DELETE /api/eventos/{id}/fotos/{fotoId}` | Excluir a foto |
| `GET /saude/viva`, `GET /saude/pronta` | Health checks |

Um evento de outro fotógrafo responde `404`. Erros seguem o formato ProblemDetails (RFC 9457).

## Envio de fotos

Até 20 arquivos por vez, de até 15 MB e 50 megapixels cada, em JPEG, PNG ou WebP. O tipo é conferido pelo conteúdo. Cada arquivo é aceito ou recusado separadamente, com o motivo na resposta.

## Testes

Os testes de integração criam um PostgreSQL e um MinIO descartáveis, então o Docker precisa estar aberto. Na raiz do repositório:

```bash
dotnet test api
```

## Rodar fora do Docker

Requer o SDK do .NET 10. Suba o banco e o MinIO e informe as configurações pelos segredos de usuário do .NET:

```bash
docker compose up -d postgres minio minio-buckets
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Database=acheiminhafoto;Username=achei;Password=SUA_SENHA" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Jwt:Chave" "UM_SEGREDO_COM_32_OU_MAIS_CARACTERES" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:Endpoint" "http://localhost:9000" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:ChaveDeAcesso" "achei-api" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:ChaveSecreta" "SENHA_DE_MINIO_APP_PASSWORD" --project api/src/AcheiMinhaFoto.Api
dotnet run --project api/src/AcheiMinhaFoto.Api
```

## Migrations

```bash
cd api
dotnet tool restore
dotnet ef migrations add NomeDaMigration -p src/AcheiMinhaFoto.Infrastructure -s src/AcheiMinhaFoto.Api -o Persistencia/Migrations
```
