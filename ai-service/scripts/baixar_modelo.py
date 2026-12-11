"""Baixa e extrai o pacote de modelos buffalo_l do InsightFace.

Os modelos prontos do InsightFace são liberados apenas para pesquisa não comercial
(veja docs/adr/0008-modelos-insightface.md). Eles não ficam no repositório.

Uso: python scripts/baixar_modelo.py [pasta_de_destino]
"""

import hashlib
import sys
import urllib.request
import zipfile
from pathlib import Path

URL = "https://github.com/deepinsight/insightface/releases/download/v0.7/buffalo_l.zip"
# calculado no primeiro download; qualquer mudança no arquivo publicado é recusada
SHA256 = "80ffe37d8a5940d59a7384c201a2a38d4741f2f3c51eef46ebb28218a7b0ca2f"
TAMANHO_ESPERADO = 288_621_354
# só detecção e reconhecimento: os demais (idade, gênero, pontos 3D) não são usados
ARQUIVOS_ESPERADOS = {"det_10g.onnx", "w600k_r50.onnx"}


def baixar(destino: Path) -> Path:
    destino.mkdir(parents=True, exist_ok=True)
    pacote = destino / "buffalo_l.zip"
    print(f"baixando {URL}")
    with urllib.request.urlopen(URL, timeout=60) as resposta, pacote.open("wb") as saida:
        hash_ = hashlib.sha256()
        total = 0
        while bloco := resposta.read(1024 * 1024):
            saida.write(bloco)
            hash_.update(bloco)
            total += len(bloco)
    print(f"{total} bytes, sha256 {hash_.hexdigest()}")
    if total != TAMANHO_ESPERADO:
        sys.exit(f"tamanho inesperado: esperava {TAMANHO_ESPERADO}")
    if SHA256 and hash_.hexdigest() != SHA256:
        pacote.unlink()
        sys.exit("sha256 diferente do esperado; o arquivo foi descartado")
    return pacote


def extrair(pacote: Path, destino: Path) -> None:
    modelos = destino / "buffalo_l"
    modelos.mkdir(exist_ok=True)
    with zipfile.ZipFile(pacote) as zip_:
        for nome in zip_.namelist():
            alvo = (modelos / Path(nome).name).resolve()
            # nomes com caminho não são aceitos: só extrai os arquivos esperados, na raiz
            if nome in ARQUIVOS_ESPERADOS and alvo.parent == modelos.resolve():
                zip_.extract(nome, modelos)
    faltando = ARQUIVOS_ESPERADOS - {p.name for p in modelos.glob("*.onnx")}
    if faltando:
        sys.exit(f"arquivos ausentes no pacote: {sorted(faltando)}")
    pacote.unlink()
    print(f"modelos em {modelos}")


if __name__ == "__main__":
    pasta = Path(sys.argv[1] if len(sys.argv) > 1 else "modelos")
    extrair(baixar(pasta), pasta)
