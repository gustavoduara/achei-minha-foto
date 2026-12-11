import pytest

from app.erros import ErroDeNegocio
from app.imagem import decodificar
from tests.conftest import gerar_imagem

LIMITE = 50_000_000


@pytest.mark.parametrize("formato", ["JPEG", "PNG", "WEBP"])
def test_aceita_os_formatos_permitidos(formato):
    matriz = decodificar(gerar_imagem(formato=formato), LIMITE)

    assert matriz.shape == (100, 200, 3)


def test_devolve_bgr():
    matriz = decodificar(gerar_imagem(formato="PNG"), LIMITE)

    # o lado esquerdo é vermelho: em BGR o último canal é o forte
    assert matriz[50, 10, 2] > 200 and matriz[50, 10, 0] < 50


def test_aplica_a_orientacao_do_exif():
    # orientação 6: a foto deve girar 90 graus e ficar em pé
    matriz = decodificar(gerar_imagem(orientacao=6), LIMITE)

    assert matriz.shape == (200, 100, 3)
    assert matriz[10, 50, 2] > 150  # topo vermelho
    assert matriz[190, 50, 0] > 150  # base azul


@pytest.mark.parametrize("conteudo", [b"", b"nao e imagem", b"<script>alert(1)</script>"])
def test_recusa_o_que_nao_e_imagem(conteudo):
    with pytest.raises(ErroDeNegocio) as erro:
        decodificar(conteudo, LIMITE)

    assert erro.value.status == 422


def test_recusa_formato_nao_aceito():
    with pytest.raises(ErroDeNegocio) as erro:
        decodificar(gerar_imagem(formato="GIF"), LIMITE)

    assert erro.value.codigo == "imagem_invalida"


def test_recusa_imagem_cortada():
    inteira = gerar_imagem(800, 800)

    with pytest.raises(ErroDeNegocio):
        decodificar(inteira[: len(inteira) // 2], LIMITE)


def test_recusa_dimensoes_exageradas_sem_abrir_a_imagem():
    with pytest.raises(ErroDeNegocio) as erro:
        decodificar(gerar_imagem(400, 400, "PNG"), pixels_maximos=1000)

    assert erro.value.status == 413
