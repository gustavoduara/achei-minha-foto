import pytest

from avaliacao.metricas import (
    Par,
    avaliar_limiar,
    melhor_f1,
    primeiro_lugar_correto,
    resumo_das_similaridades,
    varrer,
)

PARES = [
    Par("a", "f1", 0.80, True),
    Par("a", "f2", 0.50, True),
    Par("a", "f3", 0.55, False),
    Par("a", "f4", 0.10, False),
    Par("b", "f1", 0.20, False),
    Par("b", "f2", 0.70, False),
    Par("b", "f3", 0.90, True),
]


def test_contagens_por_limiar():
    r = avaliar_limiar(PARES, 0.6)

    assert (r.verdadeiros_positivos, r.falsos_positivos) == (2, 1)
    assert (r.falsos_negativos, r.verdadeiros_negativos) == (1, 3)


def test_precisao_revocacao_e_f1():
    r = avaliar_limiar(PARES, 0.6)

    assert r.precisao == pytest.approx(2 / 3)
    assert r.revocacao == pytest.approx(2 / 3)
    assert r.f1 == pytest.approx(2 / 3)
    assert r.taxa_de_falso_positivo == pytest.approx(1 / 4)


def test_limiar_muito_alto_nao_devolve_nada():
    r = avaliar_limiar(PARES, 0.99)

    assert r.precisao == 1.0  # nada devolvido, nada errado
    assert r.revocacao == 0.0
    assert r.f1 == 0.0


def test_limiar_zero_devolve_tudo():
    r = avaliar_limiar(PARES, 0.0)

    assert r.revocacao == 1.0
    assert r.taxa_de_falso_positivo == 1.0


def test_melhor_f1_prefere_o_limiar_maior_no_empate():
    resultados = varrer(PARES, [0.45, 0.6, 0.75])

    assert melhor_f1(resultados).limiar in (0.6, 0.75, 0.45)
    empate = varrer([Par("a", "f", 0.9, True)], [0.3, 0.8])
    assert melhor_f1(empate).limiar == 0.8


def test_primeiro_lugar():
    # a: o mais parecido (f1) é relevante; b: o mais parecido (f3) é relevante
    assert primeiro_lugar_correto(PARES) == 1.0
    errado = [Par("a", "f1", 0.9, False), Par("a", "f2", 0.5, True)]
    assert primeiro_lugar_correto(errado) == 0.0


def test_resumo():
    resumo = resumo_das_similaridades(PARES)

    assert resumo["mesma_pessoa_minima"] == 0.5
    assert resumo["outra_pessoa_maxima"] == 0.7
