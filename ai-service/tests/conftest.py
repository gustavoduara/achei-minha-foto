import io

import numpy as np
from PIL import Image


def gerar_imagem(
    largura: int = 200, altura: int = 100, formato: str = "JPEG", orientacao: int | None = None
) -> bytes:
    """Metade esquerda vermelha e metade direita azul, gerada em código."""
    pixels = np.zeros((altura, largura, 3), dtype=np.uint8)
    pixels[:, : largura // 2] = (255, 0, 0)
    pixels[:, largura // 2 :] = (0, 0, 255)
    imagem = Image.fromarray(pixels)
    saida = io.BytesIO()
    extras = {}
    if orientacao is not None:
        exif = Image.Exif()
        exif[0x0112] = orientacao
        extras["exif"] = exif.tobytes()
    imagem.save(saida, format=formato, **extras)
    return saida.getvalue()
