-- o serviço de ia é dono deste schema; a api nunca lê os vetores
CREATE SCHEMA IF NOT EXISTS ia;
CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE ia.rostos (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    evento_id   uuid        NOT NULL,
    foto_id     uuid        NOT NULL,
    indice      smallint    NOT NULL,
    embedding   vector(512) NOT NULL,
    caixa_x1    integer     NOT NULL,
    caixa_y1    integer     NOT NULL,
    caixa_x2    integer     NOT NULL,
    caixa_y2    integer     NOT NULL,
    confianca   real        NOT NULL,
    criado_em   timestamptz NOT NULL DEFAULT now(),
    UNIQUE (foto_id, indice)
);

-- a busca é sempre restrita a um evento, então um índice comum basta (ver o adr 7)
CREATE INDEX ix_rostos_evento ON ia.rostos (evento_id);
