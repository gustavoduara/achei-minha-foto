namespace AcheiMinhaFoto.Domain.Eventos;

public enum StatusEvento
{
    /// <summary>Visível apenas para o fotógrafo.</summary>
    Rascunho = 1,

    /// <summary>Aberto aos convidados pelo código de acesso.</summary>
    Publicado = 2,

    Encerrado = 3,
}
