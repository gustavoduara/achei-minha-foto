#!/bin/bash
# cria os buckets e o usuário da aplicação; pode ser executado várias vezes
set -euo pipefail

export MC_CONFIG_DIR=/tmp/mc
mc alias set servidor http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" >/dev/null

for bucket in originais miniaturas marca-dagua; do
  mc mb --ignore-existing "servidor/$bucket"
  # nenhum bucket é público: o acesso é sempre por url assinada
  mc anonymous set none "servidor/$bucket" >/dev/null
done

# a api não usa a conta root: só lê, grava e apaga objetos nestes buckets
mc admin policy create servidor aplicacao /scripts/politica-aplicacao.json >/dev/null
mc admin user add servidor "$MINIO_APP_USER" "$MINIO_APP_PASSWORD" >/dev/null
# anexar de novo a mesma política é um erro, que pode ser ignorado
mc admin policy attach servidor aplicacao --user "$MINIO_APP_USER" >/dev/null 2>&1 || true
# a imagem não tem grep; a comparação é feita pelo próprio bash
[[ "$(mc admin user info servidor "$MINIO_APP_USER")" == *aplicacao* ]]
echo "usuário da aplicação pronto"
