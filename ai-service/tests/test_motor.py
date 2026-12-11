import numpy as np
import pytest

from app.motor import Rosto, normalizar


def test_normalizar_devolve_vetor_unitario():
    vetor = normalizar(np.array([3.0, 4.0]))

    assert float(np.linalg.norm(vetor)) == pytest.approx(1.0)
    assert vetor.dtype == np.float32


def test_normalizar_recusa_vetor_nulo():
    with pytest.raises(ValueError):
        normalizar(np.zeros(512))


def test_medidas_do_rosto():
    rosto = Rosto(embedding=normalizar(np.ones(4)), caixa=(10, 20, 110, 80), confianca=0.9)

    assert rosto.lado_menor == 60
    assert rosto.area == 6000
