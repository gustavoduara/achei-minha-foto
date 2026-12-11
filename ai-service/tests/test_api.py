from uuid import uuid4

import pytest
from fastapi.testclient import TestClient

from app.config import Configuracoes
from app.main import criar_app
from tests.conftest import gerar_imagem
from tests.falsos import MotorFalso, RepositorioFalso, rosto

CHAVE = "k" * 32
CABECALHO = {"X-Api-Key": CHAVE}


@pytest.fixture
def config():
    return Configuracoes(banco_url="postgresql://nao-usado", chave_api=CHAVE)


@pytest.fixture
def motor():
    return MotorFalso()


@pytest.fixture
def repositorio():
    return RepositorioFalso()


@pytest.fixture
def cliente(config, motor, repositorio):
    with TestClient(criar_app(config, motor, repositorio)) as c:
        yield c


def _indexar(cliente, evento, foto, imagem=None, cabecalho=CABECALHO):
    return cliente.post(
        "/v1/indexar",
        data={"evento_id": str(evento), "foto_id": str(foto)},
        files={"imagem": ("foto.jpg", gerar_imagem() if imagem is None else imagem, "image/jpeg")},
        headers=cabecalho,
    )


def _buscar(cliente, evento, selfie=None, **dados):
    return cliente.post(
        "/v1/buscar",
        data={"evento_id": str(evento), **{k: str(v) for k, v in dados.items()}},
        files={
            "selfie": ("selfie.jpg", gerar_imagem() if selfie is None else selfie, "image/jpeg")
        },
        headers=CABECALHO,
    )


def test_saude_nao_exige_chave(cliente):
    assert cliente.get("/saude/viva").status_code == 200
    resposta = cliente.get("/saude/pronta")
    assert resposta.status_code == 200
    assert resposta.json() == {"status": "pronta", "modelo": True, "banco": True}


@pytest.mark.parametrize("cabecalho", [{}, {"X-Api-Key": "errada"}, {"X-Api-Key": CHAVE + "x"}])
def test_rotas_exigem_a_chave(cliente, cabecalho):
    resposta = _indexar(cliente, uuid4(), uuid4(), cabecalho=cabecalho)

    assert resposta.status_code == 401
    assert resposta.headers["content-type"].startswith("application/problem+json")
    assert resposta.json()["codigo"] == "nao_autorizado"


def test_indexa_todos_os_rostos_mas_ignora_os_minusculos(cliente, motor, repositorio):
    motor.rostos = [rosto([1, 0]), rosto([0, 1]), rosto([1, 1], lado=20)]
    evento, foto = uuid4(), uuid4()

    resposta = _indexar(cliente, evento, foto)

    assert resposta.status_code == 200
    assert resposta.json()["rostos_detectados"] == 3
    assert resposta.json()["rostos_indexados"] == 2
    assert len(repositorio.dados[(evento, foto)]) == 2


def test_foto_sem_rosto_e_aceita_e_limpa_o_que_havia(cliente, motor, repositorio):
    evento, foto = uuid4(), uuid4()
    motor.rostos = [rosto([1, 0])]
    _indexar(cliente, evento, foto)

    motor.rostos = []
    resposta = _indexar(cliente, evento, foto)

    assert resposta.json()["rostos_indexados"] == 0
    assert repositorio.dados[(evento, foto)] == []


def test_busca_devolve_as_fotos_do_evento_por_similaridade(cliente, motor):
    evento, perto, medio = uuid4(), uuid4(), uuid4()
    motor.rostos = [rosto([1, 0.05])]
    _indexar(cliente, evento, perto)
    motor.rostos = [rosto([1, 1])]
    _indexar(cliente, evento, medio)
    motor.rostos = [rosto([0, 1])]
    _indexar(cliente, evento, uuid4())

    motor.rostos = [rosto([1, 0])]
    resposta = _buscar(cliente, evento, limiar=0.5)

    assert resposta.status_code == 200
    corpo = resposta.json()
    assert [f["foto_id"] for f in corpo["fotos"]] == [str(perto), str(medio)]
    assert corpo["limiar"] == 0.5 and corpo["total"] == 2


def test_busca_nao_enxerga_outro_evento(cliente, motor):
    evento, outro = uuid4(), uuid4()
    motor.rostos = [rosto([1, 0])]
    _indexar(cliente, evento, uuid4())

    assert _buscar(cliente, outro, limiar=0.0).json()["total"] == 0


def test_limiar_padrao_vem_da_configuracao(cliente, motor, config):
    motor.rostos = [rosto([1, 0])]

    assert _buscar(cliente, uuid4()).json()["limiar"] == config.limiar_padrao


@pytest.mark.parametrize(
    ("rostos", "codigo"),
    [
        ([], "nenhum_rosto"),
        ([rosto([1, 0]), rosto([0, 1])], "varios_rostos"),
        ([rosto([1, 0], lado=30)], "rosto_pequeno"),
    ],
)
def test_selfie_precisa_ter_um_rosto_grande_o_bastante(cliente, motor, rostos, codigo):
    motor.rostos = rostos

    resposta = _buscar(cliente, uuid4())

    assert resposta.status_code == 422
    assert resposta.json()["codigo"] == codigo


def test_a_selfie_nao_e_gravada(cliente, motor, repositorio):
    motor.rostos = [rosto([1, 0])]

    _buscar(cliente, uuid4())

    assert repositorio.dados == {}


@pytest.mark.parametrize("limiar", ["-0.1", "1.5", "abc"])
def test_limiar_invalido_e_recusado(cliente, motor, limiar):
    motor.rostos = [rosto([1, 0])]

    assert _buscar(cliente, uuid4(), limiar=limiar).status_code == 422


def test_arquivo_que_nao_e_imagem_e_recusado_sem_chamar_o_modelo(cliente, motor):
    resposta = _indexar(cliente, uuid4(), uuid4(), imagem=b"nao e imagem")

    assert resposta.status_code == 422
    assert resposta.json()["codigo"] == "imagem_invalida"
    assert motor.chamadas == 0


def test_arquivo_vazio_e_arquivo_grande(cliente, config):
    assert _indexar(cliente, uuid4(), uuid4(), imagem=b"").status_code == 422
    grande = b"0" * (config.tamanho_maximo_bytes + 1)
    resposta = _indexar(cliente, uuid4(), uuid4(), imagem=grande)

    assert resposta.status_code == 413


def test_ids_invalidos_sao_recusados(cliente):
    resposta = cliente.post(
        "/v1/indexar",
        data={"evento_id": "x", "foto_id": "y"},
        files={"imagem": ("a.jpg", gerar_imagem(), "image/jpeg")},
        headers=CABECALHO,
    )

    assert resposta.status_code == 422


def test_exclusao_por_foto_e_por_evento(cliente, motor, repositorio):
    evento, foto, outra = uuid4(), uuid4(), uuid4()
    motor.rostos = [rosto([1, 0]), rosto([0, 1])]
    _indexar(cliente, evento, foto)
    _indexar(cliente, evento, outra)

    uma = cliente.delete(f"/v1/eventos/{evento}/fotos/{foto}/rostos", headers=CABECALHO)
    todas = cliente.delete(f"/v1/eventos/{evento}/rostos", headers=CABECALHO)

    assert uma.json() == {"rostos_removidos": 2}
    assert todas.json() == {"rostos_removidos": 2}
    assert repositorio.dados == {}
    assert cliente.delete(f"/v1/eventos/{evento}/rostos").status_code == 401


def _excluir_do_titular(cliente, evento, selfie=None, cabecalho=CABECALHO, **dados):
    return cliente.post(
        f"/v1/eventos/{evento}/rostos/excluir-semelhantes",
        data={k: str(v) for k, v in dados.items()},
        files={
            "selfie": ("selfie.jpg", gerar_imagem() if selfie is None else selfie, "image/jpeg")
        },
        headers=cabecalho,
    )


def test_exclusao_do_titular_remove_so_os_rostos_parecidos(cliente, motor, repositorio):
    evento, foto = uuid4(), uuid4()
    motor.rostos = [rosto([1, 0]), rosto([0, 1])]
    _indexar(cliente, evento, foto)

    motor.rostos = [rosto([1, 0])]
    resposta = _excluir_do_titular(cliente, evento, limiar=0.9)

    assert resposta.status_code == 200
    assert resposta.json() == {"rostos_removidos": 1}
    # o outro rosto da mesma foto continua na busca
    restantes = repositorio.dados[(evento, foto)]
    assert len(restantes) == 1 and float(restantes[0].embedding @ rosto([0, 1]).embedding) > 0.99


def test_exclusao_do_titular_nao_toca_em_outro_evento(cliente, motor, repositorio):
    evento, outro = uuid4(), uuid4()
    motor.rostos = [rosto([1, 0])]
    _indexar(cliente, evento, uuid4())
    _indexar(cliente, outro, uuid4())

    _excluir_do_titular(cliente, evento, limiar=0.9)

    assert sum(len(r) for (e, _), r in repositorio.dados.items() if e == outro) == 1


def test_exclusao_do_titular_exige_chave_e_selfie_valida(cliente, motor):
    evento = uuid4()

    assert _excluir_do_titular(cliente, evento, cabecalho={}).status_code == 401
    motor.rostos = []
    assert _excluir_do_titular(cliente, evento).status_code == 422
    motor.rostos = [rosto([1, 0]), rosto([0, 1])]
    assert _excluir_do_titular(cliente, evento).status_code == 422
