namespace AcheiMinhaFoto.Application.Comum;

public class NaoEncontradoException(string mensagem) : Exception(mensagem);

public class ConflitoException(string mensagem) : Exception(mensagem);

/// <summary>A pessoa está identificada (ou não precisa estar), mas não tem permissão: 403.</summary>
public class AcessoNegadoException(string mensagem) : Exception(mensagem);

/// <summary>Um serviço de fora (pagamento) está fora do ar; repetir mais tarde pode funcionar: 503.</summary>
public class ServicoIndisponivelException(string mensagem) : Exception(mensagem);

public class NaoAutorizadoException(string mensagem) : Exception(mensagem);
