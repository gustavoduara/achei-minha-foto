#!/usr/bin/env bash
# sobe a infraestrutura e confere se tudo ficou pronto
set -euo pipefail
cd "$(dirname "$0")/../.."

docker compose up -d --build --wait postgres minio rabbitmq api ia web

extensao=$(docker compose exec -T postgres sh -c \
  'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -tAc "select 1 from pg_extension where extname = '\''vector'\''"')
test "$extensao" = "1" || { echo "extensão vector ausente"; exit 1; }

porta=$(docker compose port minio 9000 | cut -d: -f2)
status=$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:${porta}/originais/")
test "$status" = "403" || { echo "bucket originais respondeu $status em vez de 403"; exit 1; }

porta_api=$(docker compose port api 8080 | cut -d: -f2)
curl -sf -o /dev/null "http://127.0.0.1:${porta_api}/saude/pronta" || { echo "a api não ficou pronta"; exit 1; }

porta_ia=$(docker compose port ia 8000 | cut -d: -f2)
status=$(curl -s -o /dev/null -w '%{http_code}' -X POST "http://127.0.0.1:${porta_ia}/v1/buscar")
test "$status" = "401" || { echo "o serviço de ia respondeu $status sem chave, esperava 401"; exit 1; }
curl -sf -o /dev/null "http://127.0.0.1:${porta_ia}/saude/pronta" || { echo "o serviço de ia não ficou pronto"; exit 1; }

porta_web=$(docker compose port web 80 | cut -d: -f2)
curl -sf "http://127.0.0.1:${porta_web}/eventos" | grep -q "<app-root" || { echo "o front não respondeu"; exit 1; }
curl -sfI "http://127.0.0.1:${porta_web}/" | grep -qi "^content-security-policy:" || { echo "o front está sem política de conteúdo"; exit 1; }
status=$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:${porta_web}/api/auth/eu")
test "$status" = "401" || { echo "o front não repassou /api (respondeu $status)"; exit 1; }

status=$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:${porta_web}/api/publico/eventos/ZZZZZZZZ")
test "$status" = "404" || { echo "a rota pública do convidado respondeu $status em vez de 404"; exit 1; }
curl -sf "http://127.0.0.1:${porta_web}/e/ZZZZZZZZ" | grep -q "<app-root" || { echo "a página do convidado não abriu"; exit 1; }

echo "ambiente ok"
