using AcheiMinhaFoto.Domain.Auditoria;

namespace AcheiMinhaFoto.Application.Abstracoes;

/// <summary>Só inserção: a auditoria nunca é alterada nem apagada pela aplicação.</summary>
public interface IAuditoriaRepository
{
    void Adicionar(RegistroDeAuditoria registro);
}
