import re
from pathlib import Path
from uuid import uuid4

import numpy as np
import psycopg
import pytest
from testcontainers.community.postgres import PostgresContainer

from app import migracoes
from app.motor import Rosto, normalizar
from app.repositorio import RepositorioDeRostos

pytestmark = pytest.mark.integracao

RAIZ = Path(__file__).resolve().parents[2]


def _imagem_do_compose() -> str:
    texto = (RAIZ / "compose.yaml").read_text(encoding="utf-8")
    # a mesma imagem (e digest) do ambiente de desenvolvimento
    return re.search(r"image: (pgvector/pgvector:\S+)", texto).group(1)


@pytest.fixture(scope="module")
def url_do_banco():
    with PostgresContainer(_imagem_do_compose(), driver=None) as banco:
        yield banco.get_connection_url()


@pytest.fixture(scope="module")
def repositorio(url_do_banco):
    migracoes.aplicar(url_do_banco)
    repo = RepositorioDeRostos(url_do_banco)
    yield repo
    repo.fechar()


def _rosto(vetor: list[float], tamanho: int = 512) -> Rosto:
    base = np.zeros(tamanho, dtype=np.float32)
    base[: len(vetor)] = vetor
    return Rosto(embedding=normalizar(base), caixa=(0, 0, 100, 100), confianca=0.99)


def test_migracoes_sao_idempotentes(url_do_banco, repositorio):
    assert migracoes.aplicar(url_do_banco) == []
    with psycopg.connect(url_do_banco) as con:
        assert con.execute("SELECT count(*) FROM ia.migracoes").fetchone()[0] == 1


def test_busca_ordena_por_similaridade_e_respeita_o_limiar(repositorio):
    evento, perto, medio, longe = uuid4(), uuid4(), uuid4(), uuid4()
    repositorio.substituir(evento, perto, [_rosto([1, 0.05])])
    repositorio.substituir(evento, medio, [_rosto([1, 1])])
    repositorio.substituir(evento, longe, [_rosto([0, 1])])

    resultado = repositorio.buscar(evento, _rosto([1, 0]).embedding, limiar=0.5, limite=10)

    assert [r.foto_id for r in resultado] == [perto, medio]
    assert resultado[0].similaridade == pytest.approx(0.9988, abs=1e-3)
    assert resultado[1].similaridade == pytest.approx(0.7071, abs=1e-3)


def test_foto_com_varios_rostos_aparece_uma_vez(repositorio):
    evento, foto = uuid4(), uuid4()
    repositorio.substituir(evento, foto, [_rosto([1, 0]), _rosto([1, 0.1]), _rosto([0, 1])])

    resultado = repositorio.buscar(evento, _rosto([1, 0]).embedding, limiar=0.5, limite=10)

    assert [r.foto_id for r in resultado] == [foto]


def test_eventos_sao_isolados(repositorio):
    evento_a, evento_b, foto = uuid4(), uuid4(), uuid4()
    repositorio.substituir(evento_a, foto, [_rosto([1, 0])])

    assert repositorio.buscar(evento_b, _rosto([1, 0]).embedding, limiar=0.0, limite=10) == []
    # apagar com o evento errado não remove nada
    assert repositorio.excluir_foto(evento_b, foto) == 0
    assert len(repositorio.buscar(evento_a, _rosto([1, 0]).embedding, 0.0, 10)) == 1


def test_indexar_de_novo_substitui_os_rostos(repositorio, url_do_banco):
    evento, foto = uuid4(), uuid4()
    repositorio.substituir(evento, foto, [_rosto([1, 0]), _rosto([0, 1])])
    repositorio.substituir(evento, foto, [_rosto([1, 1])])

    with psycopg.connect(url_do_banco) as con:
        total = con.execute("SELECT count(*) FROM ia.rostos WHERE foto_id = %s", (foto,)).fetchone()
    assert total[0] == 1


def test_substituir_por_nenhum_rosto_limpa_a_foto(repositorio):
    evento, foto = uuid4(), uuid4()
    repositorio.substituir(evento, foto, [_rosto([1, 0])])

    repositorio.substituir(evento, foto, [])

    assert repositorio.buscar(evento, _rosto([1, 0]).embedding, 0.0, 10) == []


def test_limite_corta_a_lista(repositorio):
    evento = uuid4()
    for i in range(5):
        repositorio.substituir(evento, uuid4(), [_rosto([1, i * 0.01])])

    assert len(repositorio.buscar(evento, _rosto([1, 0]).embedding, 0.0, limite=3)) == 3


def test_excluir_evento_apaga_tudo_dele(repositorio):
    evento, outro = uuid4(), uuid4()
    repositorio.substituir(evento, uuid4(), [_rosto([1, 0]), _rosto([0, 1])])
    repositorio.substituir(outro, uuid4(), [_rosto([1, 0])])

    assert repositorio.excluir_evento(evento) == 2
    assert repositorio.buscar(evento, _rosto([1, 0]).embedding, 0.0, 10) == []
    assert len(repositorio.buscar(outro, _rosto([1, 0]).embedding, 0.0, 10)) == 1


def test_excluir_semelhantes_preserva_os_outros_rostos_e_eventos(repositorio):
    evento, outro, foto = uuid4(), uuid4(), uuid4()
    repositorio.substituir(evento, foto, [_rosto([1, 0]), _rosto([0, 1])])
    repositorio.substituir(outro, uuid4(), [_rosto([1, 0])])

    removidos = repositorio.excluir_semelhantes(evento, _rosto([1, 0.01]).embedding, 0.9)

    assert removidos == 1
    achadas = repositorio.buscar(evento, _rosto([0, 1]).embedding, 0.9, 10)
    assert [c.foto_id for c in achadas] == [foto]
    assert repositorio.buscar(evento, _rosto([1, 0]).embedding, 0.9, 10) == []
    assert len(repositorio.buscar(outro, _rosto([1, 0]).embedding, 0.9, 10)) == 1


def test_pronto_depende_do_banco(repositorio):
    assert repositorio.pronto() is True
