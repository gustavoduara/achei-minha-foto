namespace AcheiMinhaFoto.Application.Comum;

public class NaoEncontradoException(string mensagem) : Exception(mensagem);

public class ConflitoException(string mensagem) : Exception(mensagem);

public class NaoAutorizadoException(string mensagem) : Exception(mensagem);
