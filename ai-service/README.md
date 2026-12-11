# Serviço de IA

Microsserviço em FastAPI que detecta rostos, guarda os embeddings no PostgreSQL (pgvector) e busca
fotos parecidas com uma selfie. Usa o InsightFace (`buffalo_l`: detector SCRFD e reconhecimento
ArcFace) em CPU. Decisões: [ADR 7](../docs/adr/0007-pgvector-busca-exata.md),
[ADR 8](../docs/adr/0008-modelos-insightface.md) e
[ADR 15](../docs/adr/0015-ia-recebe-os-bytes-da-imagem.md). Precisão medida:
[docs/PRECISAO.md](../docs/PRECISAO.md).

> O modelo `buffalo_l` é liberado apenas para pesquisa não comercial. O projeto é uma
> demonstração de portfólio.

## Rotas

Todas as rotas `/v1` exigem o cabeçalho `X-Api-Key`. Os erros seguem o formato problem details.

| Método | Rota | O que faz |
|---|---|---|
| POST | `/v1/indexar` | Recebe `evento_id`, `foto_id` e `imagem`; detecta todos os rostos e guarda os embeddings. Repetir substitui. |
| POST | `/v1/buscar` | Recebe `evento_id`, `selfie` e, opcionalmente, `limiar` e `limite`; devolve as fotos do evento por similaridade. |
| DELETE | `/v1/eventos/{evento}/fotos/{foto}/rostos` | Apaga os rostos de uma foto. |
| DELETE | `/v1/eventos/{evento}/rostos` | Apaga todos os rostos de um evento. |
| GET | `/saude/viva`, `/saude/pronta` | Sem chave. A segunda confere modelo e banco. |

A selfie precisa ter exatamente um rosto, com pelo menos 80 px de lado. Ela vive só em memória e
nunca é gravada nem registrada em log. Rostos com menos de 40 px não são indexados.

## Configuração

Variáveis de ambiente com prefixo `IA_` (veja [`app/config.py`](app/config.py)). As obrigatórias são
`IA_BANCO_URL` e `IA_CHAVE_API` (32 caracteres ou mais). `IA_LIMIAR_PADRAO` (0,45) define a similaridade
mínima da busca.

## Rodar

Com o Docker (o modelo é baixado durante a construção da imagem):

```powershell
docker compose up -d --build ia
```

Localmente:

```powershell
cd ai-service
python -m venv .venv
.venv\Scripts\pip install -r requirements-dev.txt
python scripts/baixar_modelo.py
$env:IA_BANCO_URL = "postgresql://usuario:senha@localhost:5432/banco"
$env:IA_CHAVE_API = "uma-chave-com-pelo-menos-32-caracteres"
.venv\Scripts\uvicorn app.main:app_padrao --factory --port 8000
```

## Testes

```powershell
pytest -m "not integracao"   # rápidos, sem Docker nem modelo
pytest -m integracao         # PostgreSQL com pgvector via Testcontainers (precisa do Docker)
pytest -m modelo             # modelo real; precisa de baixar_modelo.py e baixar_imagens.py
```

## Avaliação de precisão

```powershell
python avaliacao/baixar_imagens.py
python -m avaliacao.avaliar
```

Veja [docs/PRECISAO.md](../docs/PRECISAO.md) para os resultados e o que eles não provam.
