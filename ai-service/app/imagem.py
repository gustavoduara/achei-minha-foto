import io

import numpy as np
from PIL import Image, ImageOps, UnidentifiedImageError

from app.erros import ErroDeNegocio

FORMATOS_ACEITOS = {"JPEG", "PNG", "WEBP"}


def decodificar(conteudo: bytes, pixels_maximos: int) -> np.ndarray:
    """Converte JPEG, PNG ou WebP em uma matriz BGR, já na orientação correta."""
    try:
        with Image.open(io.BytesIO(conteudo)) as imagem:
            if imagem.format not in FORMATOS_ACEITOS:
                raise _invalida()
            # as dimensões vêm do cabeçalho: confere antes de alocar a imagem inteira
            largura, altura = imagem.size
            if largura * altura > pixels_maximos:
                raise ErroDeNegocio(
                    413,
                    "imagem_grande",
                    f"A imagem passa de {pixels_maximos // 1_000_000} megapixels.",
                )
            imagem.load()
            rgb = ImageOps.exif_transpose(imagem).convert("RGB")
    # o Pillow recusa sozinho dimensões absurdas, antes da nossa conferência
    except Image.DecompressionBombError as erro:
        raise ErroDeNegocio(413, "imagem_grande", "A imagem é grande demais.") from erro
    except (UnidentifiedImageError, OSError, SyntaxError, ValueError) as erro:
        raise _invalida() from erro

    return np.ascontiguousarray(np.asarray(rgb)[:, :, ::-1])


def _invalida() -> ErroDeNegocio:
    return ErroDeNegocio(
        422, "imagem_invalida", "O arquivo não é uma imagem JPEG, PNG ou WebP válida."
    )
