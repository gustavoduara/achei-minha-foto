# Produção

`infra/compose.producao.yaml` é um **exemplo** para uma máquina só. Ele foi testado localmente com os testes
de ponta a ponta, não em um servidor público.

```bash
docker compose -f compose.yaml -f infra/compose.producao.yaml up -d --build --wait
```

## O que o exemplo muda

- Ambiente `Production`: a API recusa os segredos de exemplo, desliga o Swagger e não aceita o pagamento
  simulado sem permissão explícita.
- Só o front e os arquivos publicam porta, e apenas em `127.0.0.1`.
- Reinício automático e logs com rotação.

## O que você precisa providenciar

1. **HTTPS**: um proxy com certificado na frente do front (`WEB_PORT`) e dos arquivos (`MINIO_PORT`), em dois
   nomes. Ele deve enviar `X-Forwarded-For` e o cabeçalho `Strict-Transport-Security`.
2. No `.env`, além das variáveis do `.env.example` com segredos novos:

   | Variável | Valor |
   |---|---|
   | `ARQUIVOS_ENDERECO` | endereço público dos arquivos, por exemplo `https://arquivos.exemplo.com.br` |
   | `PAGAMENTO_PROVEDOR` | `MercadoPago`, com as credenciais; ou `Simulado` só para demonstração |
   | `PERMITIR_PAGAMENTO_SIMULADO` | `true` apenas em demonstração |
   | `PROXY_EXTERNO` | IP com que o nginx enxerga o seu proxy, se não for `172.31.250.1` |

3. **Cópias de segurança** dos volumes do PostgreSQL e do MinIO.

Sem o `PROXY_EXTERNO` correto, o limite de requisições passa a valer para todos os visitantes juntos. Confira
nos logs do `web` se aparece o IP de quem acessou.

## Fora do escopo

Alta disponibilidade, gestor de segredos, TLS entre os serviços e usuário de banco separado para a IA.
