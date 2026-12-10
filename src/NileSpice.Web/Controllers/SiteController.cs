using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Site;
using NileSpice.Domain.Site;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Where admins edit the site itself: its words, photos, hours, colors and everything else people see.</summary>
[Route("site")]
[Authorize(Policy = nameof(Permission.EditSite))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SiteController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, PhotoCredits credits)
    : AppController(sender, text, errors)
{
    [HttpGet("")]
    public IActionResult Index() => View();

    [HttpGet("welcome")]
    public Task<IActionResult> Welcome(CancellationToken cancellationToken) => Open(SitePart.Welcome, WelcomeForm.From, cancellationToken);

    [HttpPost("welcome")]
    public Task<IActionResult> Welcome(WelcomeForm form, CancellationToken cancellationToken) => Save(form, form.ToCommand, cancellationToken);

    [HttpGet("dishes")]
    public Task<IActionResult> Dishes(CancellationToken cancellationToken) => Open(SitePart.Dishes, DishesForm.From, cancellationToken);

    [HttpPost("dishes")]
    public Task<IActionResult> Dishes(DishesForm form, CancellationToken cancellationToken) => Save(form, form.ToCommand, cancellationToken);

    [HttpGet("story")]
    public Task<IActionResult> Story(CancellationToken cancellationToken) => Open(SitePart.Story, StoryForm.From, cancellationToken);

    [HttpPost("story")]
    public Task<IActionResult> Story(StoryForm form, CancellationToken cancellationToken) => Save(form, form.ToCommand, cancellationToken);

    [HttpGet("visit")]
    public Task<IActionResult> Visit(CancellationToken cancellationToken) => Open(SitePart.Visit, VisitForm.From, cancellationToken);

    [HttpPost("visit")]
    public Task<IActionResult> Visit(VisitForm form, CancellationToken cancellationToken)
    {
        form.DropEmptyPhones();
        return Save(form, form.ToCommand, cancellationToken);
    }

    [HttpGet("hours")]
    public Task<IActionResult> Hours(CancellationToken cancellationToken) => Open(SitePart.Hours, HoursForm.From, cancellationToken);

    [HttpPost("hours")]
    public Task<IActionResult> Hours(HoursForm form, CancellationToken cancellationToken) => Save(form, form.ToCommand, cancellationToken);

    [HttpGet("look")]
    [Authorize(Policy = nameof(Permission.EditLook))]
    public Task<IActionResult> Look(CancellationToken cancellationToken) => Open(SitePart.Look, LookForm.From, cancellationToken);

    [HttpPost("look")]
    [Authorize(Policy = nameof(Permission.EditLook))]
    public Task<IActionResult> Look(LookForm form, CancellationToken cancellationToken) =>
        Save(form, form.ToCommand, cancellationToken, (nameof(SaveLookCommand.Logo), nameof(LookForm.Photo)));

    [HttpGet("footer")]
    public Task<IActionResult> Footer(CancellationToken cancellationToken) =>
        Open(SitePart.Footer, part => FooterForm.From(part, credits.Original), cancellationToken);

    [HttpPost("footer")]
    public Task<IActionResult> Footer(FooterForm form, CancellationToken cancellationToken) =>
        Save(form, () => form.ToCommand(credits.Original), cancellationToken);

    [HttpGet("emails")]
    public Task<IActionResult> Emails(CancellationToken cancellationToken) => Open(SitePart.Emails, EmailsForm.From, cancellationToken);

    [HttpPost("emails")]
    public Task<IActionResult> Emails(EmailsForm form, CancellationToken cancellationToken) => Save(form, form.ToCommand, cancellationToken);

    [HttpGet("booking-emails")]
    public IActionResult BookingEmails() => View();

    [HttpGet("booking-emails/{slug}")]
    public Task<IActionResult> BookingEmail(string slug, CancellationToken cancellationToken) =>
        BookingEmailPages.PartOf(slug) is { } part ? Open(part, found => BookingEmailForm.From(slug, found), cancellationToken) : Task.FromResult<IActionResult>(NotFound());

    [HttpPost("booking-emails/{slug}")]
    public Task<IActionResult> BookingEmail(string slug, BookingEmailForm form, CancellationToken cancellationToken)
    {
        if (BookingEmailPages.PartOf(slug) is null) return Task.FromResult<IActionResult>(NotFound());

        form.Slug = slug;
        return Save(form, form.ToCommand, cancellationToken);
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(SitePart part, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest();

        var result = await Sender.Send(new ResetPartCommand(part), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        Notify(Text["This part is back to how it was at first."]);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("words")]
    public async Task<IActionResult> Words(string? q, bool changed, int page, CancellationToken cancellationToken)
    {
        var words = await Sender.Send(new ListWordsQuery(q, changed, page), cancellationToken);
        return words.IsSuccess ? View(new WordsPage(words.Value, q, changed)) : Forbid();
    }

    [HttpGet("words/edit")]
    public async Task<IActionResult> Word(WordArea area, string? key, CancellationToken cancellationToken)
    {
        var word = await Sender.Send(new GetWordQuery(area, key ?? ""), cancellationToken);
        return word.IsSuccess ? View(WordForm.From(word.Value)) : Refusal(word) ?? BadRequest();
    }

    [HttpPost("words/edit")]
    public async Task<IActionResult> Word(WordForm form, CancellationToken cancellationToken)
    {
        var word = await Sender.Send(new GetWordQuery(form.Area, form.Key ?? ""), cancellationToken);
        if (word.IsFailure) return Refusal(word) ?? BadRequest();

        var result = await Sender.Send(new SaveWordsCommand([form.ToEdit()]), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, ("Words[0].English", nameof(form.English)), ("Words[0].Arabic", nameof(form.Arabic)));
            form.Original = word.Value.Original;
            form.IsChanged = word.Value.IsChanged;
            return View(form);
        }

        Notify(Text["Saved. Guests see it now."]);
        return RedirectToAction(nameof(Words));
    }

    [HttpPost("words/reset")]
    public async Task<IActionResult> ResetWord(WordArea area, string? key, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ResetWordCommand(area, key ?? ""), cancellationToken);
        if (result.IsFailure) return Refusal(result) ?? BadRequest();

        Notify(Text["The first text is back."]);
        return RedirectToAction(nameof(Words));
    }

    private async Task<IActionResult> Open<TForm>(SitePart part, Func<EditablePart, TForm> toForm, CancellationToken cancellationToken)
    {
        var found = await Sender.Send(new GetPartQuery(part), cancellationToken);
        return found.IsSuccess ? View(toForm(found.Value)) : Forbid();
    }

    private async Task<IActionResult> Save(
        PartForm form, Func<ICommand> toCommand, CancellationToken cancellationToken, params (string From, string To)[] fieldNames)
    {
        if (!form.HasItsOwnWords()) return BadRequest();
        if (!ModelState.IsValid) return View(form);

        var result = await Sender.Send(toCommand(), cancellationToken);
        if (result.IsFailure)
        {
            if (Refusal(result) is { } refusal) return refusal;
            AddErrors(result, fieldNames);
            return View(form);
        }

        Notify(Text["Saved. Guests see it now."]);
        return RedirectToAction(nameof(Index));
    }
}
