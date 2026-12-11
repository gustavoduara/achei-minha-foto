"""Ponta a ponta com o modelo de verdade. Pulado se o modelo ou as imagens não foram baixados."""

from pathlib import Path
from uuid import uuid4

import pytest
from fastapi.testclient import TestClient

from app.config import Configuracoes
from app.main import criar_app
from app.motor import MotorInsightFace
from tests.falsos import RepositorioFalso

RAIZ = Path(__file__).resolve().parents[1]
MODELO = RAIZ / "modelos" / "buffalo_l"
IMAGENS = RAIZ / "avaliacao" / "imagens"
CHAVE = "k" * 32

pytestmark = [
    pytest.mark.modelo,
    pytest.mark.skipif(
        not (MODELO / "w600k_r50.onnx").exists() or not (IMAGENS / "meir-01.jpg").exists(),
        reason="rode scripts/baixar_modelo.py e avaliacao/baixar_imagens.py",
    ),
]


@pytest.fixture(scope="module")
def cliente():
    config = Configuracoes(banco_url="-", chave_api=CHAVE, modelo_dir=str(MODELO))
    motor = MotorInsightFace(str(MODELO), config.deteccao_tamanho, config.deteccao_confianca)
    with TestClient(criar_app(config, motor, RepositorioFalso())) as c:
        yield c


def _enviar(cliente, rota, arquivo, campo, **dados):
    return cliente.post(
        rota,
        data={k: str(v) for k, v in dados.items()},
        files={campo: (arquivo, (IMAGENS / arquivo).read_bytes(), "image/jpeg")},
        headers={"X-Api-Key": CHAVE},
    )


def test_acha_a_mesma_pessoa_e_nao_acha_outra(cliente):
    evento = uuid4()
    fotos = {}
    for arquivo in ["meir-02.jpg", "mann-02.jpg", "cassada-01.jpg"]:
        fotos[arquivo] = uuid4()
        resposta = _enviar(
            cliente, "/v1/indexar", arquivo, "imagem", evento_id=evento, foto_id=fotos[arquivo]
        )
        assert resposta.json()["rostos_indexados"] == 1

    resposta = _enviar(cliente, "/v1/buscar", "meir-03.jpg", "selfie", evento_id=evento)

    assert resposta.status_code == 200
    achadas = [f["foto_id"] for f in resposta.json()["fotos"]]
    assert achadas == [str(fotos["meir-02.jpg"])]


def test_foto_com_duas_pessoas_indexa_os_dois_rostos(cliente):
    resposta = _enviar(
        cliente, "/v1/indexar", "grupo-01.jpg", "imagem", evento_id=uuid4(), foto_id=uuid4()
    )

    assert resposta.json()["rostos_detectados"] == 2


def test_selfie_de_foto_com_duas_pessoas_e_recusada(cliente):
    resposta = _enviar(cliente, "/v1/buscar", "grupo-01.jpg", "selfie", evento_id=uuid4())

    assert resposta.status_code == 422
    assert resposta.json()["codigo"] == "varios_rostos"
