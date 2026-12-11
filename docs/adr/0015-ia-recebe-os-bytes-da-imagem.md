# 15. O serviço de IA recebe os bytes da imagem, sem acesso ao armazenamento

- Situação: aceita
- Data: 2026-12-11

## Contexto

Para indexar uma foto, o serviço de IA precisa da imagem. Há duas formas: a API manda o
conteúdo na requisição, ou manda só uma referência e o serviço busca no MinIO.

## Decisão

A API envia a imagem em `multipart/form-data` para `POST /v1/indexar`. O serviço de IA **não
tem credenciais do armazenamento**. A busca por selfie segue o mesmo caminho: a selfie vai na
requisição, é processada em memória e descartada.

A autenticação entre os dois serviços é uma chave compartilhada no cabeçalho `X-Api-Key`,
comparada em tempo constante. As rotas de saúde ficam abertas.

## Consequências

- Se o serviço de IA for invadido, o atacante não alcança as fotos originais, só os vetores.
- Uma credencial a menos para guardar, rotacionar e restringir.
- A API precisa ler o original do armazenamento e reenviá-lo: um salto de rede a mais por
  foto (15 MB no máximo). Para o volume de um evento, o custo é aceitável e o worker da fase 4
  faz isso em segundo plano.
- O serviço fica testável sem MinIO.
- A chave compartilhada protege contra chamadas diretas na rede interna, mas não substitui
  isolar o serviço: ele só publica a porta em `127.0.0.1` e, em produção, fica numa rede interna.
