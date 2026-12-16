using AcheiMinhaFoto.Domain.Comum;

namespace AcheiMinhaFoto.Domain.Eventos;

public class Evento : Entidade
{
    public const int TamanhoMaximoNome = 150;
    public const int TamanhoMaximoLocal = 150;
    public const int TamanhoMaximoDescricao = 1000;
    public const decimal PrecoMaximo = 10_000m;
    public const int RetencaoPadraoDias = 30;
    public const int RetencaoMaximaDias = 180;

    public Guid FotografoId { get; private set; }
    public string Nome { get; private set; } = null!;
    public string? Descricao { get; private set; }
    public string? Local { get; private set; }
    public DateOnly Data { get; private set; }
    public decimal PrecoPorFoto { get; private set; }
    public int DiasRetencao { get; private set; }
    public string CodigoAcesso { get; private set; } = null!;
    public StatusEvento Status { get; private set; }

    /// <summary>Quando os rostos do evento foram apagados da IA; a busca fecha nesse momento.</summary>
    public DateTimeOffset? BiometriaExcluidaEm { get; private set; }

    /// <summary>Só eventos publicados, com os rostos ainda guardados, podem ser pesquisados por selfie.</summary>
    public bool AceitaBusca => Status == StatusEvento.Publicado && BiometriaExcluidaEm is null;

    /// <summary>A partir deste dia os dados biométricos do evento devem ser apagados.</summary>
    public DateOnly ExcluirBiometriaEm => Data.AddDays(DiasRetencao);

    private Evento() { }

    public static Evento Criar(Guid fotografoId, DadosEvento dados, DateTimeOffset agora)
    {
        var evento = new Evento
        {
            FotografoId = fotografoId,
            CodigoAcesso = Eventos.CodigoAcesso.Gerar(),
            Status = StatusEvento.Rascunho,
            CriadoEm = agora,
        };
        evento.Aplicar(dados);
        return evento;
    }

    public void Atualizar(DadosEvento dados)
    {
        GarantirNaoEncerrado();
        // quem já consentiu aceitou uma data de exclusão: depois de publicado ela só pode ser antecipada
        if (Status == StatusEvento.Publicado && dados.Data.AddDays(dados.DiasRetencao) > ExcluirBiometriaEm)
            throw new RegraDeNegocioException("Depois de publicado, o prazo de guarda dos rostos não pode ser adiado.");
        Aplicar(dados);
    }

    public void Publicar()
    {
        GarantirNaoEncerrado();
        Status = StatusEvento.Publicado;
    }

    public void Encerrar() => Status = StatusEvento.Encerrado;

    /// <summary>Encerrado não aceita mais busca, então os rostos já não têm uso e saem antes do prazo.</summary>
    public bool BiometriaVenceu(DateOnly hoje) =>
        BiometriaExcluidaEm is null && (Status == StatusEvento.Encerrado || ExcluirBiometriaEm <= hoje);

    public void MarcarBiometriaExcluida(DateTimeOffset agora) => BiometriaExcluidaEm ??= agora;

    /// <summary>Depois de publicado pode haver compras, então o evento só pode ser encerrado.</summary>
    public void GarantirQuePodeSerExcluido()
    {
        if (Status != StatusEvento.Rascunho)
            throw new RegraDeNegocioException("Apenas rascunhos podem ser excluídos. Encerre o evento.");
    }

    public void GarantirQueAceitaFotos()
    {
        if (Status == StatusEvento.Encerrado)
            throw new RegraDeNegocioException("Um evento encerrado não aceita novas fotos.");
        if (BiometriaExcluidaEm is not null)
            throw new RegraDeNegocioException("Os dados biométricos deste evento já foram apagados; não é possível enviar novas fotos.");
    }

    public void GarantirQueAindaGuardaBiometria()
    {
        if (BiometriaExcluidaEm is not null)
            throw new RegraDeNegocioException("Os dados biométricos deste evento já foram apagados.");
    }

    private void GarantirNaoEncerrado()
    {
        if (Status == StatusEvento.Encerrado)
            throw new RegraDeNegocioException("Um evento encerrado não pode ser alterado.");
    }

    private void Aplicar(DadosEvento dados)
    {
        if (dados.PrecoPorFoto is <= 0 or > PrecoMaximo)
            throw new RegraDeNegocioException($"O preço por foto deve ser maior que zero e no máximo {PrecoMaximo:0}.");
        if (decimal.Round(dados.PrecoPorFoto, 2) != dados.PrecoPorFoto)
            throw new RegraDeNegocioException("O preço aceita no máximo duas casas decimais.");
        if (dados.DiasRetencao is < 1 or > RetencaoMaximaDias)
            throw new RegraDeNegocioException($"A retenção deve ficar entre 1 e {RetencaoMaximaDias} dias.");

        Nome = Garantir.Texto(dados.Nome, "Nome", TamanhoMaximoNome);
        Descricao = Garantir.TextoOpcional(dados.Descricao, "Descrição", TamanhoMaximoDescricao);
        Local = Garantir.TextoOpcional(dados.Local, "Local", TamanhoMaximoLocal);
        Data = dados.Data;
        PrecoPorFoto = dados.PrecoPorFoto;
        DiasRetencao = dados.DiasRetencao;
    }
}
