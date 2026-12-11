"""Baixa as imagens listadas em dataset.json para avaliacao/imagens (fora do git).

São retratos de astronautas da NASA em domínio público, do Wikimedia Commons. Rostos são
dados biométricos: as imagens ficam só na máquina de quem roda a avaliação.

Uso: python avaliacao/baixar_imagens.py
"""

import json
import sys
import time
import urllib.request
from pathlib import Path

PASTA = Path(__file__).resolve().parent
USER_AGENT = "AcheiMinhaFoto-avaliacao/0.4 (projeto de portfolio)"


def main() -> int:
    manifesto = json.loads((PASTA / "dataset.json").read_text(encoding="utf-8"))
    destino = PASTA / "imagens"
    destino.mkdir(exist_ok=True)
    falhas = 0
    for item in manifesto["imagens"]:
        alvo = destino / item["arquivo"]
        if alvo.exists() and alvo.stat().st_size > 0:
            continue
        pedido = urllib.request.Request(item["url"], headers={"User-Agent": USER_AGENT})
        try:
            with urllib.request.urlopen(pedido, timeout=60) as resposta:
                alvo.write_bytes(resposta.read())
            print(f"baixada {item['arquivo']} ({alvo.stat().st_size // 1024} KB)")
        except OSError as erro:
            falhas += 1
            print(f"falhou {item['arquivo']}: {erro}", file=sys.stderr)
        time.sleep(1.5)  # educado com o servidor
    return 1 if falhas else 0


if __name__ == "__main__":
    sys.exit(main())
