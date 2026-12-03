using Microsoft.AspNetCore.Mvc;
using NileSpice.Application.Abstractions.Identity;

namespace NileSpice.Web.ViewComponents;

public sealed record ExternalButton(string Provider, bool IsReady);

public sealed record ExternalButtonsModel(IReadOnlyList<ExternalButton> Buttons, string? ReturnUrl);

/// <summary>The "Continue with Google" button.</summary>
public sealed class ExternalButtonsViewComponent(IExternalLogins logins, IHostEnvironment environment) : ViewComponent
{
    public IViewComponentResult Invoke(string? returnUrl)
    {
        // Visitors never see a button that doesn't work. Developers see it greyed out, as a reminder to add the keys.
        var visible = logins.Providers.Where(p => p.IsReady || environment.IsDevelopment());
        return View(new ExternalButtonsModel([.. visible.Select(p => new ExternalButton(p.Name, p.IsReady))], returnUrl));
    }
}
