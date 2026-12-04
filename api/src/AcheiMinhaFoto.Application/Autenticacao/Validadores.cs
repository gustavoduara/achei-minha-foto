using AcheiMinhaFoto.Domain.Usuarios;
using FluentValidation;

namespace AcheiMinhaFoto.Application.Autenticacao;

public class CadastroValidator : AbstractValidator<CadastroRequest>
{
    public const int SenhaMinima = 10;
    public const int SenhaMaxima = 128;

    public CadastroValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(Usuario.TamanhoMaximoNome);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(Usuario.TamanhoMaximoEmail);
        RuleFor(x => x.Senha).NotEmpty().MinimumLength(SenhaMinima).MaximumLength(SenhaMaxima);
        // administradores não se cadastram pela api
        RuleFor(x => x.Perfil)
            .Must(perfil => perfil is Perfil.Fotografo or Perfil.Convidado)
            .WithMessage("Escolha o perfil Fotografo ou Convidado.");
    }
}

public class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(Usuario.TamanhoMaximoEmail);
        RuleFor(x => x.Senha).NotEmpty().MaximumLength(CadastroValidator.SenhaMaxima);
    }
}

public class RefreshValidator : AbstractValidator<RefreshRequest>
{
    public RefreshValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(200);
}
