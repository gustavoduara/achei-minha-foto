# 07. Embeddings no pgvector com busca exata

- Situação: aceita
- Data: 2026-12-04

## Contexto

A busca é sempre restrita a um evento, que tem no máximo alguns milhares de rostos.

## Decisão

O serviço de IA é dono do schema `ia`. A busca filtra pelo evento e compara todos os rostos dele, sem índice aproximado.

## Consequências

Resultados exatos e simples de testar. Índices aproximados com filtro podem perder resultados; só valerão a pena com volume muito maior.
