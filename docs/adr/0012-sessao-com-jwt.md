# 12. Sessão com JWT curto e refresh token rotativo

- Situação: aceita
- Data: 2026-12-04

## Contexto

A API precisa autenticar um front-end separado sem manter sessão no servidor, e permitir encerrar sessões.

## Decisão

Token de acesso JWT (HMAC-SHA256) com 15 minutos e refresh token aleatório de 256 bits com 7 dias. Do refresh token só o hash é gravado. Cada renovação consome o token de forma atômica e emite outro; se um token já consumido reaparece, todas as sessões do usuário são revogadas.

## Consequências

- O token de acesso não pode ser revogado antes de expirar; por isso a validade é curta.
- Um cliente que repita uma renovação (por exemplo, em duas abas) perde a sessão. O front-end precisa serializar as renovações.
- O limite de tentativas de login entra na fase 5.
