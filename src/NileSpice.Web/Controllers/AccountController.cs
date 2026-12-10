using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

[Route("account")]
public sealed class AccountController(
    ISender sender,
    IStringLocalizer<UiText> text,
    IStringLocalizer<ErrorText> errors,
    ITextFormat format,
    IOptions<SiteOptions> site)
    : AppController(sender, text, errors)
{
    /// <summary>Sends people who just signed in to the right place.</summary>
    [HttpGet("start")]
    [Authorize]
    public IActionResult Start() =>
        Redirect(User.Can(Permission.SeeStaffPages) ? "/staff" : "/");

    [HttpGet("sign-in")]
    public IActionResult SignIn(string? returnUrl, string? external)
    {
        var failed = external == "failed";
        if (User.Identity?.IsAuthenticated == true)
        {
            if (failed) TempData["Problem"] = ErrorMessage(AccountErrors.ExternalFailed);
            return failed ? RedirectToAction(nameof(Profile)) : RedirectToAction(nameof(Start));
        }

        if (failed) ModelState.AddModelError("", ErrorMessage(AccountErrors.ExternalFailed));
        return View(new SignInForm { ReturnUrl = returnUrl });
    }

    [HttpPost("sign-in")]
    public async Task<IActionResult> SignIn(SignInForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(new SignInCommand(form.Login, form.Password, form.Remember), cancellationToken);
        if (result.IsSuccess) return RedirectToLocal(form.ReturnUrl, "/account/start");

        AddErrors(result);
        return View(form);
    }

    [HttpPost("sign-out")]
    public async Task<IActionResult> SignOutNow(CancellationToken cancellationToken)
    {
        await Sender.Send(new SignOutCommand(), cancellationToken);
        return Redirect("/");
    }

    [HttpGet("register")]
    public IActionResult Register(string? returnUrl) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction(nameof(Start)) : View(new RegisterForm { ReturnUrl = returnUrl });

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(
            new RegisterCommand(form.FullName, form.Email, form.BirthDate, form.Password, form.Phone, form.Upload()), cancellationToken);
        if (result.IsSuccess) return RedirectToLocal(form.ReturnUrl, "/");

        AddErrors(result);
        return View(form);
    }

    [HttpGet("denied")]
    public IActionResult Denied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("Error", StatusCodes.Status403Forbidden);
    }

    [HttpGet("profile")]
    [Authorize]
    public Task<IActionResult> Profile(CancellationToken cancellationToken) => ShowProfile(cancellationToken);

    [HttpPost("photo")]
    [Authorize]
    public async Task<IActionResult> UploadPhoto(IFormFile? photoFile, CancellationToken cancellationToken)
    {
        if (photoFile is not null) return await FinishPhoto(await Sender.Send(new UploadPhotoCommand(photoFile.Upload()), cancellationToken), cancellationToken);

        ModelState.AddModelError("PhotoFile", Text["Choose a photo"]);
        return await ShowProfile(cancellationToken);
    }

    [HttpPost("photo/link")]
    [Authorize(Policy = nameof(Permission.EditSite))]
    public async Task<IActionResult> UsePhotoLink(string? photo, CancellationToken cancellationToken) =>
        await FinishPhoto(await Sender.Send(new UsePhotoLinkCommand(photo), cancellationToken), cancellationToken);

    [HttpPost("photo/delete")]
    [Authorize]
    public async Task<IActionResult> DeletePhoto(CancellationToken cancellationToken) =>
        await FinishPhoto(await Sender.Send(new DeletePhotoCommand(), cancellationToken), cancellationToken);

    [HttpGet("phone")]
    [Authorize]
    public async Task<IActionResult> Phone(CancellationToken cancellationToken)
    {
        var profile = await Sender.Send(new GetProfileQuery(), cancellationToken);
        return profile.IsSuccess ? View(PhoneForm.From(profile.Value.User)) : Refusal(profile) ?? BadRequest();
    }

    [HttpPost("phone")]
    [Authorize]
    public async Task<IActionResult> Phone(PhoneForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(new ChangePhoneCommand(form.Phone), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result);
            return View(form);
        }

        Notify(Text["Your mobile number is saved."]);
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet("password")]
    [Authorize]
    public async Task<IActionResult> Password(CancellationToken cancellationToken)
    {
        var profile = await Sender.Send(new GetProfileQuery(), cancellationToken);
        return profile.IsSuccess
            ? View(new ChangePasswordForm { HasPassword = profile.Value.User.HasPassword })
            : Refusal(profile) ?? BadRequest();
    }

    [HttpPost("password")]
    [Authorize]
    public async Task<IActionResult> Password(ChangePasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(new ChangePasswordCommand(form.CurrentPassword, form.NewPassword), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, ("Password", nameof(form.NewPassword)));
            return View(form);
        }

        Notify(Text["Password saved."]);
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordForm());

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        // Never built from the request: a forged Host header would put someone else's address in the email.
        var siteUrl = site.Value.PublicUrl.TrimEnd('/');
        var result = await Sender.Send(
            new ForgotPasswordCommand(form.Email, $"{siteUrl}/account/reset-password", format.Language), cancellationToken);
        if (result.IsSuccess) return View("ForgotPasswordSent", Inboxes.For(form.Email));

        AddErrors(result);
        return View(form);
    }

    [HttpGet("reset-password")]
    public IActionResult ResetPassword(string? email, string? token) =>
        View(new ResetPasswordForm { Email = email ?? "", Token = token ?? "" });

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(new ResetPasswordCommand(form.Email, form.Token, form.NewPassword), cancellationToken);
        if (result.IsFailure)
        {
            AddErrors(result, ("Password", nameof(form.NewPassword)));
            return View(form);
        }

        Notify(Text["Password saved. Sign in with it now."]);
        return RedirectToAction(nameof(SignIn));
    }

    private async Task<IActionResult> ShowProfile(CancellationToken cancellationToken)
    {
        var profile = await Sender.Send(new GetProfileQuery(), cancellationToken);
        return profile.IsSuccess ? View(nameof(Profile), profile.Value) : Refusal(profile) ?? BadRequest();
    }

    private async Task<IActionResult> FinishPhoto(Result result, CancellationToken cancellationToken)
    {
        if (result.IsSuccess)
        {
            Notify(Text["Your photo is saved."]);
            return RedirectToAction(nameof(Profile));
        }

        if (Refusal(result) is { } refusal) return refusal;
        AddErrors(result);
        return await ShowProfile(cancellationToken);
    }
}
