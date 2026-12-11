"""Mede a precisão do reconhecimento com as imagens de dataset.json.

Cada foto de consulta é comparada com todas as fotos da galeria, do mesmo jeito que a busca
real faz: vale o rosto mais parecido de cada foto. O resultado vai para a saída em Markdown.

Pré-requisitos: scripts/baixar_modelo.py e avaliacao/baixar_imagens.py.
Uso: python -m avaliacao.avaliar [--saida docs/resultado.md]
"""

import argparse
import json
import sys
from pathlib import Path

import numpy as np

from app.config import Configuracoes
from app.imagem import decodificar
from app.motor import MotorInsightFace, Rosto
from avaliacao.metricas import (
    Par,
    melhor_f1,
    primeiro_lugar_correto,
    resumo_das_similaridades,
    varrer,
)

RAIZ = Path(__file__).resolve().parent
LIMIARES = [round(x, 2) for x in np.arange(0.20, 0.71, 0.05)]


def carregar() -> list[dict]:
    return json.loads((RAIZ / "dataset.json").read_text(encoding="utf-8"))["imagens"]


def detectar_todas(imagens: list[dict], motor: MotorInsightFace) -> dict[str, list[Rosto]]:
    config = Configuracoes(banco_url="-", chave_api="x" * 32)
    rostos = {}
    for item in imagens:
        caminho = RAIZ / "imagens" / item["arquivo"]
        if not caminho.exists():
            sys.exit(f"falta {caminho}; rode avaliacao/baixar_imagens.py")
        matriz = decodificar(caminho.read_bytes(), config.pixels_maximos)
        rostos[item["arquivo"]] = motor.detectar(matriz)
    return rostos


def montar_pares(imagens: list[dict], rostos: dict[str, list[Rosto]], minimo_galeria: int):
    config = Configuracoes(banco_url="-", chave_api="x" * 32)
    galeria = [i for i in imagens if i["papel"] == "galeria"]
    consultas = [i for i in imagens if i["papel"] == "consulta"]
    pares, problemas = [], []
    for consulta in consultas:
        achados = rostos[consulta["arquivo"]]
        if len(achados) != 1 or achados[0].lado_menor < config.rosto_minimo_selfie_px:
            problemas.append(
                f"consulta {consulta['arquivo']}: {len(achados)} rosto(s), seria recusada"
            )
            continue
        pessoa = consulta["pessoas"][0]
        for foto in galeria:
            uteis = [r for r in rostos[foto["arquivo"]] if r.lado_menor >= minimo_galeria]
            if not uteis:
                continue
            melhor = max(float(r.embedding @ achados[0].embedding) for r in uteis)
            pares.append(
                Par(consulta["arquivo"], foto["arquivo"], melhor, pessoa in foto["pessoas"])
            )
    return pares, problemas


def relatorio(imagens, rostos, pares, problemas) -> str:
    config = Configuracoes(banco_url="-", chave_api="x" * 32)
    resultados = varrer(pares, LIMIARES)
    melhor = melhor_f1(resultados)
    resumo = resumo_das_similaridades(pares)
    galeria = [i for i in imagens if i["papel"] == "galeria"]
    total_rostos = sum(len(rostos[i["arquivo"]]) for i in imagens)
    linhas = [
        f"- Imagens: {len(imagens)} ({len(galeria)} na galeria, "
        f"{len(imagens) - len(galeria)} de consulta); rostos detectados: {total_rostos}",
        f"- Pares consulta × foto avaliados: {len(pares)} "
        f"({sum(p.relevante for p in pares)} com a pessoa certa)",
        f"- Primeiro resultado correto: {primeiro_lugar_correto(pares):.0%}",
        f"- Similaridade média, mesma pessoa: {resumo['mesma_pessoa_media']:.3f} "
        f"(mínima {resumo['mesma_pessoa_minima']:.3f})",
        f"- Similaridade média, pessoas diferentes: {resumo['outra_pessoa_media']:.3f} "
        f"(máxima {resumo['outra_pessoa_maxima']:.3f})",
        f"- Melhor F1 no limiar {melhor.limiar:.2f} (padrão do serviço: {config.limiar_padrao})",
        *[f"- Aviso: {p}" for p in problemas],
        "",
        "| Limiar | Precisão | Revocação | F1 | Falsos positivos | Taxa de falso positivo |",
        "|---:|---:|---:|---:|---:|---:|",
    ]
    for r in resultados:
        linhas.append(
            f"| {r.limiar:.2f} | {r.precisao:.1%} | {r.revocacao:.1%} | {r.f1:.3f} | "
            f"{r.falsos_positivos} | {r.taxa_de_falso_positivo:.1%} |"
        )
    return "\n".join(linhas) + "\n"


def main() -> int:
    argumentos = argparse.ArgumentParser()
    argumentos.add_argument("--saida")
    argumentos.add_argument("--modelo", default="modelos/buffalo_l")
    dados = argumentos.parse_args()

    config = Configuracoes(banco_url="-", chave_api="x" * 32)
    motor = MotorInsightFace(dados.modelo, config.deteccao_tamanho, config.deteccao_confianca)
    imagens = carregar()
    rostos = detectar_todas(imagens, motor)
    pares, problemas = montar_pares(imagens, rostos, config.rosto_minimo_indexacao_px)
    texto = relatorio(imagens, rostos, pares, problemas)
    print(texto)
    if dados.saida:
        Path(dados.saida).write_text(texto, encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
