"""Soma relatórios no formato Cobertura e escreve a cobertura de linhas em Markdown.

Uso: python resumo-cobertura.py "Título" relatorio.xml [outro.xml ...]

Uma linha coberta em qualquer um dos relatórios conta como coberta (testes de unidade e de
integração medem os mesmos arquivos). As migrations são geradas e ficam de fora.
"""

import os
import sys
import xml.etree.ElementTree as ET


def ler(caminhos):
    linhas = {}
    for caminho in caminhos:
        raiz = ET.parse(caminho).getroot()
        origem = raiz.findtext("sources/source", default="")
        for classe in raiz.iter("class"):
            arquivo = os.path.normpath(os.path.join(origem, classe.get("filename")))
            if "Migrations" in arquivo.split(os.sep):
                continue
            for linha in classe.iter("line"):
                chave = (arquivo, int(linha.get("number")))
                linhas[chave] = linhas.get(chave, False) or int(linha.get("hits")) > 0
    return linhas


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    titulo, caminhos = sys.argv[1], sys.argv[2:]
    linhas = ler(caminhos)
    if not linhas:
        sys.exit("nenhuma linha encontrada nos relatórios")
    cobertas = sum(linhas.values())
    print(f"### Cobertura: {titulo}\n")
    print("| Linhas cobertas | Total | Percentual |")
    print("|---|---|---|")
    print(f"| {cobertas} | {len(linhas)} | {100 * cobertas / len(linhas):.1f}% |")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
