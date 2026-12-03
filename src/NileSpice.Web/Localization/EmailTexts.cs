using System.Globalization;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;

namespace NileSpice.Web.Localization;

public sealed class EmailTexts(IStringLocalizer<UiText> text) : IEmailTexts
{
    public PasswordResetText PasswordReset(string name, Language language)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language == Language.Arabic ? "ar" : "en");
        try
        {
            var site = text["Nile & Spice"].Value;
            return new PasswordResetText(
                site,
                text["Reset your {0} password", site],
                text["Hello {0},", name],
                text["You asked for a new password for your {0} account. Press the button to choose one. The link works for one hour.", site],
                text["Choose your new password"],
                text["If you didn't ask for this, ignore this email."]);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}
