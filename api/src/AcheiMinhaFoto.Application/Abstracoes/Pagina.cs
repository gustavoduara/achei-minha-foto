namespace AcheiMinhaFoto.Application.Abstracoes;

public record Pagina<T>(IReadOnlyList<T> Itens, int Numero, int Tamanho, int Total);
