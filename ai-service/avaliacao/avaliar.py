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

import cv2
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


def _reduzir(imagem: np.ndarray, rosto: Rosto) -> np.ndarray:
    fator = 100 / rosto.lado_menor  # deixa o rosto com cerca de 100 px
    return cv2.resize(imagem, None, fx=fator, fy=fator, interpolation=cv2.INTER_AREA)


def _girar(imagem: np.ndarray, graus: float) -> np.ndarray:
    altura, largura = imagem.shape[:2]
    matriz = cv2.getRotationMatrix2D((largura / 2, altura / 2), graus, 1.0)
    return cv2.warpAffine(imagem, matriz, (largura, altura), borderMode=cv2.BORDER_REPLICATE)


def _jpeg(imagem: np.ndarray, qualidade: int) -> np.ndarray:
    _, dados = cv2.imencode(".jpg", imagem, [cv2.IMWRITE_JPEG_QUALITY, qualidade])
    return cv2.imdecode(dados, cv2.IMREAD_COLOR)


# condições comuns de selfie, aplicadas às imagens de consulta
VARIACOES = {
    "original": lambda img, r: img,
    "espelhada (câmera frontal)": lambda img, r: cv2.flip(img, 1),
    "inclinada 20°": lambda img, r: _girar(img, 20),
    "pouca luz (40% do brilho)": lambda img, r: (img * 0.4).astype(np.uint8),
    "desfocada (gaussiana 9 px)": lambda img, r: cv2.GaussianBlur(img, (0, 0), 9),
    "compressão forte (JPEG 15)": lambda img, r: _jpeg(img, 15),
    "rosto pequeno (~100 px)": _reduzir,
}


def avaliar_variacoes(imagens, rostos, motor, limiar: float) -> list[str]:
    config = Configuracoes(banco_url="-", chave_api="x" * 32)
    galeria = [i for i in imagens if i["papel"] == "galeria"]
    consultas = [i for i in imagens if i["papel"] == "consulta"]
    linhas = [
        "| Variação da selfie | Recusadas | Primeiro correto | Revocação | Falsos positivos |",
        "|---|---:|---:|---:|---:|",
    ]
    for nome, transformar in VARIACOES.items():
        pares, recusadas = [], 0
        for consulta in consultas:
            original = rostos[consulta["arquivo"]]
            if len(original) != 1:
                continue
            matriz = decodificar(
                (RAIZ / "imagens" / consulta["arquivo"]).read_bytes(), config.pixels_maximos
            )
            achados = motor.detectar(transformar(matriz, original[0]))
            if len(achados) != 1 or achados[0].lado_menor < config.rosto_minimo_selfie_px:
                recusadas += 1
                continue
            pessoa = consulta["pessoas"][0]
            for foto in galeria:
                uteis = [
                    r
                    for r in rostos[foto["arquivo"]]
                    if r.lado_menor >= config.rosto_minimo_indexacao_px
                ]
                if uteis:
                    melhor = max(float(r.embedding @ achados[0].embedding) for r in uteis)
                    pares.append(
                        Par(consulta["arquivo"], foto["arquivo"], melhor, pessoa in foto["pessoas"])
                    )
        if pares:
            r = varrer(pares, [limiar])[0]
            linhas.append(
                f"| {nome} | {recusadas} de {len(consultas)} | {primeiro_lugar_correto(pares):.0%} "
                f"| {r.revocacao:.0%} | {r.falsos_positivos} |"
            )
        else:
            linhas.append(f"| {nome} | {recusadas} de {len(consultas)} | n/d | n/d | n/d |")
    return linhas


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
    texto += f"\nCom o limiar padrão ({config.limiar_padrao}), por variação da consulta:\n\n"
    texto += "\n".join(avaliar_variacoes(imagens, rostos, motor, config.limiar_padrao)) + "\n"
    print(texto)
    if dados.saida:
        Path(dados.saida).write_text(texto, encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
