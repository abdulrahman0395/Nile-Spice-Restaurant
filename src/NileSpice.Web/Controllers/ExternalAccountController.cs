using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Infrastructure.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Sign-in with Google.</summary>
[Route("account")]
public sealed class ExternalAccountController(
    ISender sender,
    IStringLocalizer<UiText> text,
    IStringLocalizer<ErrorText> errors,
    IExternalLogins logins,
    ICurrentUser currentUser,
    ExternalChallenge challenge)
    : AppController(sender, text, errors)
{
    [HttpPost("external/{provider}")]
    public IActionResult Begin(string provider, string? returnUrl)
    {
        if (Find(provider) is not { IsReady: true } found) return NotFound();
        var back = Url.Action(nameof(Callback), new { returnUrl })!;
        return Challenge(challenge.Prepare(found.Name, back), found.Name);
    }

    [HttpGet("external-callback")]
    public async Task<IActionResult> Callback(string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ExternalSignInCommand(), cancellationToken);
        if (result.IsFailure)
        {
            NotifyProblem(result);
            return Redirect("/account/sign-in");
        }

        return result.Value
            ? RedirectToLocal(returnUrl, "/account/start")
            : RedirectToAction(nameof(Complete), new { returnUrl });
    }

    [HttpGet("complete")]
    public async Task<IActionResult> Complete(string? returnUrl, CancellationToken cancellationToken)
    {
        var pending = await Sender.Send(new GetPendingExternalProfileQuery(), cancellationToken);
        if (pending.IsFailure)
        {
            NotifyProblem(pending);
            return Redirect("/account/sign-in");
        }

        return View(new CompleteSignUpForm
        {
            Provider = pending.Value.Provider,
            FullName = pending.Value.FullName ?? "",
            Email = pending.Value.Email!,
            ReturnUrl = returnUrl
        });
    }

    [HttpPost("complete")]
    public async Task<IActionResult> Complete(CompleteSignUpForm form, CancellationToken cancellationToken)
    {
        var pending = await Sender.Send(new GetPendingExternalProfileQuery(), cancellationToken);
        if (pending.IsFailure)
        {
            NotifyProblem(pending);
            return Redirect("/account/sign-in");
        }

        form.Provider = pending.Value.Provider;
        form.Email = pending.Value.Email!;
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new CompleteExternalSignUpCommand(form.FullName, form.BirthDate, form.Phone), cancellationToken);
        if (result.IsSuccess) return RedirectToLocal(form.ReturnUrl, "/");

        AddErrors(result);
        return View(form);
    }

    [HttpPost("connect/{provider}")]
    [Authorize]
    public IActionResult BeginConnect(string provider)
    {
        if (Find(provider) is not { IsReady: true } found) return NotFound();
        return Challenge(challenge.Prepare(found.Name, Url.Action(nameof(FinishConnect))!, currentUser.Id), found.Name);
    }

    [HttpGet("connect-callback")]
    [Authorize]
    public async Task<IActionResult> FinishConnect(CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ConnectExternalLoginCommand(), cancellationToken);
        if (result.IsSuccess) Notify(Text["{0} connected.", Text[result.Value].Value]);
        else NotifyProblem(result);
        return Redirect("/account/profile");
    }

    [HttpPost("disconnect/{provider}")]
    [Authorize]
    public async Task<IActionResult> Disconnect(string provider, CancellationToken cancellationToken)
    {
        if (Find(provider) is not { } found) return NotFound();

        var result = await Sender.Send(new DisconnectExternalLoginCommand(found.Name), cancellationToken);
        if (result.IsSuccess) Notify(Text["{0} disconnected.", Text[found.Name].Value]);
        else NotifyProblem(result);
        return Redirect("/account/profile");
    }

    // Addresses on this site are lowercase ("google"), but the provider's real name is "Google".
    private ExternalProvider? Find(string provider) =>
        logins.Providers.FirstOrDefault(p => p.Name.Equals(provider, StringComparison.OrdinalIgnoreCase));
}
