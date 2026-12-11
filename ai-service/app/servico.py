import logging
import threading
import time
from uuid import UUID

from app.config import Configuracoes
from app.erros import ErroDeNegocio
from app.esquemas import BuscaResposta, FotoEncontrada, IndexacaoResposta
from app.imagem import decodificar
from app.motor import Motor, Rosto
from app.repositorio import RepositorioDeRostos

log = logging.getLogger("ia")


class ServicoDeRostos:
    def __init__(self, config: Configuracoes, motor: Motor, repositorio: RepositorioDeRostos):
        self._config = config
        self._motor = motor
        self._repositorio = repositorio
        # o modelo usa vários núcleos por imagem: poucas passam por vez, as demais esperam
        self._vagas = threading.BoundedSemaphore(config.concorrencia)

    def indexar(self, evento_id: UUID, foto_id: UUID, conteudo: bytes) -> IndexacaoResposta:
        inicio = time.perf_counter()
        detectados = self._detectar(conteudo)
        uteis = [r for r in detectados if r.lado_menor >= self._config.rosto_minimo_indexacao_px]
        self._repositorio.substituir(evento_id, foto_id, uteis)
        log.info(
            "foto indexada evento=%s foto=%s detectados=%d indexados=%d ms=%d",
            evento_id,
            foto_id,
            len(detectados),
            len(uteis),
            (time.perf_counter() - inicio) * 1000,
        )
        return IndexacaoResposta(
            evento_id=evento_id,
            foto_id=foto_id,
            rostos_detectados=len(detectados),
            rostos_indexados=len(uteis),
        )

    def buscar(
        self, evento_id: UUID, selfie: bytes, limiar: float | None, limite: int | None
    ) -> BuscaResposta:
        """Compara a selfie, que existe só em memória, com os rostos do evento."""
        rosto = self._rosto_da_selfie(selfie)
        limiar_usado = self._config.limiar_padrao if limiar is None else limiar
        limite_usado = min(limite or self._config.limite_padrao, self._config.limite_maximo)
        encontradas = self._repositorio.buscar(
            evento_id, rosto.embedding, limiar_usado, limite_usado
        )
        # o log não guarda a selfie nem o embedding, apenas contagens
        log.info(
            "busca evento=%s limiar=%.2f encontradas=%d", evento_id, limiar_usado, len(encontradas)
        )
        return BuscaResposta(
            evento_id=evento_id,
            limiar=limiar_usado,
            total=len(encontradas),
            fotos=[
                FotoEncontrada(foto_id=c.foto_id, similaridade=c.similaridade) for c in encontradas
            ],
        )

    def excluir_do_titular(self, evento_id: UUID, selfie: bytes, limiar: float | None) -> int:
        """Apaga do evento os rostos parecidos com a selfie, que existe só em memória."""
        rosto = self._rosto_da_selfie(selfie)
        limiar_usado = self._config.limiar_padrao if limiar is None else limiar
        removidos = self._repositorio.excluir_semelhantes(evento_id, rosto.embedding, limiar_usado)
        log.info("rostos do titular removidos evento=%s total=%d", evento_id, removidos)
        return removidos

    def excluir_foto(self, evento_id: UUID, foto_id: UUID) -> int:
        return self._repositorio.excluir_foto(evento_id, foto_id)

    def excluir_evento(self, evento_id: UUID) -> int:
        removidos = self._repositorio.excluir_evento(evento_id)
        log.info("rostos do evento removidos evento=%s total=%d", evento_id, removidos)
        return removidos

    def _rosto_da_selfie(self, selfie: bytes) -> Rosto:
        rostos = self._detectar(selfie)
        if not rostos:
            raise ErroDeNegocio(422, "nenhum_rosto", "Não encontramos um rosto na selfie.")
        if len(rostos) > 1:
            raise ErroDeNegocio(
                422, "varios_rostos", "Há mais de um rosto na imagem. Envie uma selfie só sua."
            )
        rosto = rostos[0]
        if rosto.lado_menor < self._config.rosto_minimo_selfie_px:
            raise ErroDeNegocio(
                422, "rosto_pequeno", "O rosto está pequeno demais. Aproxime-se da câmera."
            )
        return rosto

    def _detectar(self, conteudo: bytes) -> list[Rosto]:
        imagem = decodificar(conteudo, self._config.pixels_maximos)
        if not self._vagas.acquire(timeout=30):
            raise ErroDeNegocio(503, "ocupado", "O serviço está ocupado. Tente novamente.")
        try:
            return self._motor.detectar(imagem)
        finally:
            self._vagas.release()
