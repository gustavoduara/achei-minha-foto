namespace AcheiMinhaFoto.Domain.Comum;

/// <summary>Violação de uma regra de negócio; a mensagem pode ser mostrada ao usuário.</summary>
public class RegraDeNegocioException(string mensagem) : Exception(mensagem);
