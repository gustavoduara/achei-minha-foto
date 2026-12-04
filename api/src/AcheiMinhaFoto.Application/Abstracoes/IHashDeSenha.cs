namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IHashDeSenha
{
    string Gerar(string senha);
    bool Conferir(string hash, string senha);
}
