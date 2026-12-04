namespace AcheiMinhaFoto.Domain.Comum;

public abstract class Entidade
{
    // versão 7 é ordenável pelo tempo, o que evita fragmentar o índice da chave primária
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public DateTimeOffset CriadoEm { get; protected set; }
}
