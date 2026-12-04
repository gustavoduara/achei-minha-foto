# 04. MinIO pela imagem da Chainguard

- Situação: aceita
- Data: 2026-12-04

## Contexto

O repositório comunitário do MinIO foi arquivado e não há mais imagens oficiais novas.

## Decisão

Manter o MinIO usando a imagem `cgr.dev/chainguard/minio`, fixada por digest. A aplicação usa somente a API S3.

## Consequências

A imagem gratuita só oferece a tag `latest`, então atualizar exige trocar o digest de propósito. Se a imagem deixar de existir, outro servidor compatível com S3 substitui o MinIO sem mudar o código.
