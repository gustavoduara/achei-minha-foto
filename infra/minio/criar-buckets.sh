#!/bin/bash
# cria os buckets da aplicação; pode ser executado várias vezes
set -euo pipefail

export MC_CONFIG_DIR=/tmp/mc
mc alias set servidor http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null

for bucket in originais miniaturas marca-dagua; do
  mc mb --ignore-existing "servidor/$bucket"
  # nenhum bucket é público: o acesso é sempre por url assinada
  mc anonymous set none "servidor/$bucket" >/dev/null
done
