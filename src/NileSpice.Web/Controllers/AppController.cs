using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Common;
using NileSpice.Web.Localization;

namespace NileSpice.Web.Controllers;

public abstract class AppController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors) : Controller
{
    protected ISender Sender { get; } = sender;

    protected IStringLocalizer<UiText> Text { get; } = text;

    /// <summary>A short message shown after the next page loads.</summary>
    protected void Notify(string message) => TempData["Notice"] = message;

    protected void NotifyProblem(Result result) => TempData["Problem"] = ErrorMessage(result.Errors[0]);

    protected string ErrorMessage(Error error) => errors[error.Code];

    /// <summary>Puts each error next to the form field it belongs to.</summary>
    protected void AddErrors(Result result, params (string From, string To)[] fieldNames)
    {
        foreach (var error in result.Errors)
        {
            var field = fieldNames.FirstOrDefault(f => f.From == error.Field).To ?? error.Field ?? "";
            ModelState.AddModelError(field, ErrorMessage(error));
        }
    }

    /// <summary>Answers "not found" or "not allowed" when that's why the request failed. Otherwise null.</summary>
    protected IActionResult? Refusal(Result result)
    {
        if (result.Has(ErrorKind.NotFound)) return NotFound();
        return result.Has(ErrorKind.Forbidden) ? Forbid() : null;
    }

    protected IActionResult RedirectToLocal(string? returnUrl, string fallback) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : LocalRedirect(fallback);
}
