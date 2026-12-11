from collections.abc import Sequence
from dataclasses import dataclass
from uuid import UUID

import numpy as np
from pgvector.psycopg import register_vector
from psycopg_pool import ConnectionPool

from app.motor import Rosto


@dataclass(frozen=True)
class Correspondencia:
    foto_id: UUID
    similaridade: float


class RepositorioDeRostos:
    """Embeddings no PostgreSQL com pgvector. Toda consulta é restrita a um evento."""

    def __init__(self, banco_url: str, conexoes_maximas: int = 8):
        self._pool = ConnectionPool(
            banco_url,
            min_size=1,
            max_size=conexoes_maximas,
            configure=register_vector,
            open=True,
            kwargs={"autocommit": False},
        )

    def fechar(self) -> None:
        self._pool.close()

    def pronto(self) -> bool:
        try:
            with self._pool.connection(timeout=3) as conexao:
                conexao.execute("SELECT 1 FROM ia.rostos LIMIT 1")
            return True
        except Exception:
            return False

    def substituir(self, evento_id: UUID, foto_id: UUID, rostos: Sequence[Rosto]) -> None:
        """Troca todos os rostos da foto de uma vez, então indexar de novo não duplica."""
        with self._pool.connection() as conexao, conexao.transaction():
            conexao.execute(
                "DELETE FROM ia.rostos WHERE foto_id = %s AND evento_id = %s", (foto_id, evento_id)
            )
            with conexao.cursor() as cursor:
                cursor.executemany(
                    "INSERT INTO ia.rostos (evento_id, foto_id, indice, embedding, caixa_x1, "
                    "caixa_y1, caixa_x2, caixa_y2, confianca) VALUES (%s,%s,%s,%s,%s,%s,%s,%s,%s)",
                    [
                        (evento_id, foto_id, indice, r.embedding, *r.caixa, r.confianca)
                        for indice, r in enumerate(rostos)
                    ],
                )

    def buscar(
        self, evento_id: UUID, embedding: np.ndarray, limiar: float, limite: int
    ) -> list[Correspondencia]:
        """Fotos do evento com algum rosto parecido, da mais para a menos parecida.

        A similaridade é o cosseno (1 menos a distância cosseno do pgvector). Uma foto com
        vários rostos parecidos conta uma vez, pelo melhor deles.
        """
        with self._pool.connection() as conexao:
            linhas = conexao.execute(
                "SELECT foto_id, similaridade FROM ("
                "  SELECT foto_id, MAX(1 - (embedding <=> %(v)s)) AS similaridade"
                "  FROM ia.rostos WHERE evento_id = %(evento)s GROUP BY foto_id"
                ") fotos WHERE similaridade >= %(limiar)s"
                " ORDER BY similaridade DESC, foto_id LIMIT %(limite)s",
                {"v": embedding, "evento": evento_id, "limiar": limiar, "limite": limite},
            ).fetchall()
        return [Correspondencia(foto_id, float(sim)) for foto_id, sim in linhas]

    def excluir_semelhantes(self, evento_id: UUID, embedding: np.ndarray, limiar: float) -> int:
        """Apaga só os rostos do evento parecidos com o embedding (direito de exclusão do titular).

        Os outros rostos da mesma foto ficam, para não tirar terceiros da busca.
        """
        with self._pool.connection() as conexao:
            return conexao.execute(
                "DELETE FROM ia.rostos WHERE evento_id = %(evento)s"
                " AND 1 - (embedding <=> %(v)s) >= %(limiar)s",
                {"evento": evento_id, "v": embedding, "limiar": limiar},
            ).rowcount

    def excluir_foto(self, evento_id: UUID, foto_id: UUID) -> int:
        with self._pool.connection() as conexao:
            return conexao.execute(
                "DELETE FROM ia.rostos WHERE foto_id = %s AND evento_id = %s", (foto_id, evento_id)
            ).rowcount

    def excluir_evento(self, evento_id: UUID) -> int:
        with self._pool.connection() as conexao:
            return conexao.execute(
                "DELETE FROM ia.rostos WHERE evento_id = %s", (evento_id,)
            ).rowcount
