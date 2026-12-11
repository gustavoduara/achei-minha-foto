"""Cálculo das métricas de busca. Funções puras, sem modelo nem banco."""

from dataclasses import dataclass

import numpy as np


@dataclass(frozen=True)
class Par:
    """Uma consulta contra uma foto da galeria."""

    consulta: str
    foto: str
    similaridade: float
    relevante: bool  # a pessoa da consulta aparece na foto


@dataclass(frozen=True)
class Resultado:
    limiar: float
    verdadeiros_positivos: int
    falsos_positivos: int
    falsos_negativos: int
    verdadeiros_negativos: int

    @property
    def precisao(self) -> float:
        total = self.verdadeiros_positivos + self.falsos_positivos
        return self.verdadeiros_positivos / total if total else 1.0

    @property
    def revocacao(self) -> float:
        total = self.verdadeiros_positivos + self.falsos_negativos
        return self.verdadeiros_positivos / total if total else 1.0

    @property
    def f1(self) -> float:
        p, r = self.precisao, self.revocacao
        return 2 * p * r / (p + r) if p + r else 0.0

    @property
    def taxa_de_falso_positivo(self) -> float:
        """Das fotos que NÃO têm a pessoa, quantas apareceram mesmo assim."""
        total = self.falsos_positivos + self.verdadeiros_negativos
        return self.falsos_positivos / total if total else 0.0


def avaliar_limiar(pares: list[Par], limiar: float) -> Resultado:
    tp = fp = fn = tn = 0
    for par in pares:
        devolvida = par.similaridade >= limiar
        if devolvida and par.relevante:
            tp += 1
        elif devolvida:
            fp += 1
        elif par.relevante:
            fn += 1
        else:
            tn += 1
    return Resultado(limiar, tp, fp, fn, tn)


def varrer(pares: list[Par], limiares: list[float]) -> list[Resultado]:
    return [avaliar_limiar(pares, limiar) for limiar in limiares]


def melhor_f1(resultados: list[Resultado]) -> Resultado:
    # em empate, prefere o limiar maior: errar por não mostrar é melhor que mostrar foto alheia
    return max(resultados, key=lambda r: (round(r.f1, 6), r.limiar))


def primeiro_lugar_correto(pares: list[Par]) -> float:
    """Fração das consultas cujo resultado mais parecido é uma foto relevante."""
    por_consulta: dict[str, list[Par]] = {}
    for par in pares:
        por_consulta.setdefault(par.consulta, []).append(par)
    acertos = sum(
        1 for itens in por_consulta.values() if max(itens, key=lambda p: p.similaridade).relevante
    )
    return acertos / len(por_consulta) if por_consulta else 0.0


def resumo_das_similaridades(pares: list[Par]) -> dict[str, float]:
    mesmas = [p.similaridade for p in pares if p.relevante]
    outras = [p.similaridade for p in pares if not p.relevante]
    return {
        "mesma_pessoa_media": float(np.mean(mesmas)) if mesmas else 0.0,
        "mesma_pessoa_minima": float(np.min(mesmas)) if mesmas else 0.0,
        "outra_pessoa_media": float(np.mean(outras)) if outras else 0.0,
        "outra_pessoa_maxima": float(np.max(outras)) if outras else 0.0,
    }
