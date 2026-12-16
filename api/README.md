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
| `GET /api/eventos/{id}/processamento` | Contagem das fotos por estado |
| `POST /api/eventos/{id}/fotos/{fotoId}/reprocessar` | Reprocessar uma foto que falhou |
| `POST /api/eventos/{id}/processamento/reprocessar` | Reprocessar todas as que falharam |
| Hub `/hubs/progresso` | SignalR: `EntrarNoEvento(id)` e evento `ProgressoAtualizado` |
| `GET /api/publico/eventos/{codigo}` | Nome, data, local, preço por foto e o texto do termo, para mostrar antes do aceite (sem login) |
| `POST /api/publico/eventos/{codigo}/consentimentos` | Convidado aceita o termo e recebe o comprovante (sem login) |
| `POST /api/publico/eventos/{codigo}/busca` | Busca por selfie (campo `selfie`) com o cabeçalho `X-Consentimento` |
| `POST /api/publico/eventos/{codigo}/exclusao` | Titular pede a exclusão dos próprios rostos (selfie + `X-Consentimento`) |
| `DELETE /api/publico/consentimentos` | Revoga o consentimento (`X-Consentimento`) |
| `POST /api/publico/eventos/{codigo}/pedidos` | Cria o pedido (`fotoIds`, `email`) e a cobrança Pix; exige `X-Consentimento` e devolve o `token` do pedido uma única vez |
| `GET /api/publico/pedidos/{id}` | Situação do pedido (cabeçalho `X-Pedido` com o token); pago, traz um link de download de 10 min por foto |
| `POST /api/publico/pedidos/{id}/conferencia` | Pergunta ao provedor se o Pix foi pago, para quando o aviso não chegou |
| `POST /api/publico/pedidos/{id}/simulacao` | Faz de conta que o Pix foi pago; só existe com o provedor simulado |
| `POST /api/webhooks/pagamentos/{provedor}` | Aviso do provedor: `401` se a assinatura não confere, `200` nos demais casos |
| `GET /api/vendas` | Totais, vendas por evento e pedidos pagos do fotógrafo, com o e-mail do comprador mascarado |
| `GET /saude/viva`, `GET /saude/pronta` | Health checks |

Um evento de outro fotógrafo responde `404`. Erros seguem o formato ProblemDetails (RFC 9457).

## Envio de fotos

Até 20 arquivos por vez, de até 15 MB e 50 megapixels cada, em JPEG, PNG ou WebP. O tipo é conferido pelo conteúdo. Cada arquivo é aceito ou recusado separadamente, com o motivo na resposta.

## Indexação em segundo plano

Cada foto aceita vira uma mensagem no RabbitMQ; um consumidor dentro da API chama o serviço de IA e marca a foto como `Indexada`. A IA fora do ar não perde fotos: há retentativas com espera crescente (5 s, 30 s, 2 min), fila de mortas e reprocessamento manual. Veja [a arquitetura](../docs/ARQUITETURA.md#fluxo-de-indexação). Painel do broker: <http://localhost:15672>, filas `indexacao.*`.

Configuração (variáveis `Ia__*` e `RabbitMq__*`): `Ia__Url`, `Ia__ChaveApi` (a mesma `IA_CHAVE_API` do serviço de IA), `RabbitMq__Host`, `RabbitMq__Usuario`, `RabbitMq__Senha`. O compose já preenche tudo.

## LGPD e segurança

O convidado não tem conta: identifica o evento pelo código de acesso e prova o consentimento com o comprovante (`X-Consentimento`). Sem ele, ou com o de outro evento ou revogado, a busca responde `403` e a IA nem é chamada. A selfie só existe em memória. Ao fim da retenção do evento um job apaga os rostos e grava a auditoria. Detalhes em [docs/LGPD.md](../docs/LGPD.md) e no [ADR 17](../docs/adr/0017-lgpd-consentimento-e-retencao.md).

| Configuração | Padrão | Para quê |
|---|---|---|
| `Limites__PublicoPorMinuto` | 20 | requisições por IP nas rotas públicas |
| `Limites__AutenticacaoPorMinuto` | 10 | cadastro, login e renovação por IP |
| `Limites__GlobalPorMinuto` | 600 | teto geral por IP (a saúde não conta) |
| `Cors__Origens__0` | vazio | origem do front-end; vazio bloqueia qualquer outra |
| `Proxy__Confiaveis__0` | vazio | IP do proxy reverso, para ler `X-Forwarded-For` |
| `Lgpd__IntervaloDaRetencaoEmMinutos` | 60 | de quanto em quanto tempo procurar rostos vencidos |

Fora do ambiente de desenvolvimento a API se recusa a subir com os valores `troque-...` do `.env.example`.

## Pagamento e entrega

O convidado escolhe fotos e informa o e-mail; **o preço vem sempre do evento**, no servidor. O pedido nasce `AguardandoPagamento` com uma cobrança Pix válida por 30 minutos. O token que abre o pedido segue o formato do comprovante (`id.segredo`): só o hash fica no banco e o token aparece uma única vez. Token ausente, errado ou de outro pedido responde `403`, igual ao pedido inexistente.

O aviso do provedor (webhook) **não é confiável sozinho**: a API confere a assinatura em tempo constante, usa o aviso apenas para saber *qual* pagamento mudou e relê o status e o valor no provedor. O pedido só vira `Pago` se o provedor disser "aprovado" e o valor for igual ao total. Repetir o aviso não muda nada; aviso de pagamento desconhecido responde `200`. Depois de pago, cada consulta ao pedido gera links novos (10 minutos) dos originais. Fotos vendidas não podem ser apagadas (`409`).

| Configuração | Padrão | Para quê |
|---|---|---|
| `Pagamento__Provedor` | `Simulado` | `Simulado` ou `MercadoPago` |
| `Pagamento__SegredoDoWebhook` | (obrigatório) | assina os avisos do provedor simulado; 32+ caracteres |
| `Pagamento__PermitirSimuladoEmProducao` | `false` | sem isto a API se recusa a subir em produção com o provedor simulado |
| `MercadoPago__TokenDeAcesso` | vazio | credencial do painel de desenvolvedores do Mercado Pago |
| `MercadoPago__SegredoDoWebhook` | vazio | chave de assinatura dos webhooks do Mercado Pago |
| `MercadoPago__UrlDeNotificacao` | vazio | endereço público desta API, terminando em `/api/webhooks/pagamentos/mercadopago` |
| `Limites__PedidosPorMinuto` | 120 | consulta do pedido (a tela pergunta a cada poucos segundos) |

O provedor simulado guarda as cobranças no banco, assina o aviso com HMAC e segue o mesmo caminho do real, então roda sem conta e no CI. O adaptador do Mercado Pago está implementado e testado com respostas simuladas, mas **ainda não foi exercitado contra o sandbox de verdade**: isso exige credenciais de teste de quem for rodar o projeto ([ADR 20](../docs/adr/0020-pedido-pagamento-e-entrega.md)).

## Testes

Os testes de integração criam um PostgreSQL, um MinIO e um RabbitMQ descartáveis (a IA é trocada por uma falsa), então o Docker precisa estar aberto. Na raiz do repositório:

```bash
dotnet test api
```

Correlation id, health checks, telemetria e cobertura: [docs/QUALIDADE.md](../docs/QUALIDADE.md).

## Rodar fora do Docker

Requer o SDK do .NET 10. Suba o banco e o MinIO e informe as configurações pelos segredos de usuário do .NET:

```bash
docker compose up -d postgres minio minio-buckets rabbitmq ia
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Database=acheiminhafoto;Username=achei;Password=SUA_SENHA" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Jwt:Chave" "UM_SEGREDO_COM_32_OU_MAIS_CARACTERES" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:Endpoint" "http://localhost:9000" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:ChaveDeAcesso" "achei-api" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Ia:Url" "http://localhost:8000" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Ia:ChaveApi" "VALOR_DE_IA_CHAVE_API" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "RabbitMq:Host" "localhost" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "RabbitMq:Usuario" "VALOR_DE_RABBITMQ_USER" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "RabbitMq:Senha" "VALOR_DE_RABBITMQ_PASSWORD" --project api/src/AcheiMinhaFoto.Api
dotnet user-secrets set "Armazenamento:ChaveSecreta" "SENHA_DE_MINIO_APP_PASSWORD" --project api/src/AcheiMinhaFoto.Api
dotnet run --project api/src/AcheiMinhaFoto.Api
```

## Migrations

```bash
cd api
dotnet tool restore
dotnet ef migrations add NomeDaMigration -p src/AcheiMinhaFoto.Infrastructure -s src/AcheiMinhaFoto.Api -o Persistencia/Migrations
```
