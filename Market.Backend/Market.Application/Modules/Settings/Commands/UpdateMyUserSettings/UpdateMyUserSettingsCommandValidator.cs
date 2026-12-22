using Market.Shared.Options;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Settings.Commands.UpdateMyUserSettings;

public sealed class UpdateMyUserSettingsCommandValidator : AbstractValidator<UpdateMyUserSettingsCommand>
{
    public UpdateMyUserSettingsCommandValidator(IOptions<AppOptions> appOptions)
    {
        var supportedLanguages = appOptions.Value.SupportedLanguages;

        RuleFor(x => x.Theme)
            .IsInEnum()
            .WithMessage("Tema nije ispravna");

        RuleFor(x => x.Language)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Jezik je obavezan")
            .Must(language => supportedLanguages.Contains(language))
            .WithMessage($"Podrzani jezici su: {string.Join(", ", supportedLanguages)}.");
    }
}
