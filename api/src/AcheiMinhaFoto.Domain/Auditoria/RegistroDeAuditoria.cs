using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Auditoria;

/// <summary>
/// Prova de que um tratamento de dado pessoal aconteceu. Nunca guarda nome, selfie nem embedding:
/// só o tipo, o evento, quando e quantos registros foram afetados.
/// </summary>
public class RegistroDeAuditoria : Entidade
{
    public TipoDeAuditoria Tipo { get; private set; }
    public Guid EventoId { get; private set; }
    public Guid? ConsentimentoId { get; private set; }
    public int Quantidade { get; private set; }

    private RegistroDeAuditoria() { }

    public static RegistroDeAuditoria Registrar(
        TipoDeAuditoria tipo, Guid eventoId, Guid? consentimentoId, int quantidade, DateTimeOffset agora) => new()
        {
            Tipo = tipo,
            EventoId = eventoId,
            ConsentimentoId = consentimentoId,
            Quantidade = quantidade < 0 ? throw new RegraDeNegocioException("A quantidade não pode ser negativa.") : quantidade,
            CriadoEm = agora,
        };
}
