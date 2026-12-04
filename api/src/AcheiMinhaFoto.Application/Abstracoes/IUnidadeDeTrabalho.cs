namespace AcheiMinhaFoto.Application.Abstracoes;

public interface IUnidadeDeTrabalho
{
    Task SalvarAsync(CancellationToken ct);
}
