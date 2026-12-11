from pathlib import Path

import psycopg

PASTA_PADRAO = Path(__file__).resolve().parent.parent / "migracoes"

# número arbitrário que identifica este serviço no bloqueio entre instâncias
_BLOQUEIO = 7_202_612


def aplicar(banco_url: str, pasta: Path = PASTA_PADRAO) -> list[str]:
    """Aplica em ordem os arquivos .sql ainda não registrados e devolve os aplicados."""
    aplicadas: list[str] = []
    with psycopg.connect(banco_url, autocommit=True) as conexao:
        # duas instâncias subindo juntas não aplicam a mesma migração duas vezes
        conexao.execute("SELECT pg_advisory_lock(%s)", (_BLOQUEIO,))
        try:
            conexao.execute("CREATE SCHEMA IF NOT EXISTS ia")
            conexao.execute(
                "CREATE TABLE IF NOT EXISTS ia.migracoes ("
                "nome text PRIMARY KEY, aplicada_em timestamptz NOT NULL DEFAULT now())"
            )
            ja_feitas = {linha[0] for linha in conexao.execute("SELECT nome FROM ia.migracoes")}
            for arquivo in sorted(pasta.glob("*.sql")):
                if arquivo.name in ja_feitas:
                    continue
                with conexao.transaction():
                    conexao.execute(arquivo.read_text(encoding="utf-8"))
                    conexao.execute("INSERT INTO ia.migracoes (nome) VALUES (%s)", (arquivo.name,))
                aplicadas.append(arquivo.name)
        finally:
            conexao.execute("SELECT pg_advisory_unlock(%s)", (_BLOQUEIO,))
    return aplicadas
