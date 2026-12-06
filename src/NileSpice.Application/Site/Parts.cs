using FluentValidation;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Accounts;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Site;

/// <summary>One part of the site, ready to edit.</summary>
public sealed record EditablePart(SiteContent Content, IReadOnlyList<EditableWord> Words);

[RequireSignIn(Permission.EditSite)]
public sealed record GetPartQuery(SitePart Part) : IQuery<EditablePart>;

[RequireSignIn(Permission.EditSite)]
public sealed record SaveWelcomeCommand(string? Photo, PhotoUpload? Upload, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditWelcome);
}

[RequireSignIn(Permission.EditSite)]
public sealed record SaveDishesCommand(bool IsShown, int Count, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditTopDishes);
}

[RequireSignIn(Permission.EditSite)]
public sealed record SaveStoryCommand(bool IsShown, string? Photo, PhotoUpload? Upload, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditStory);
}

[RequireSignIn(Permission.EditSite)]
public sealed record SaveVisitCommand(bool IsShown, IReadOnlyList<string> Phones, string? MapLink, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditVisit);
}

[RequireSignIn(Permission.EditSite)]
public sealed record SaveHoursCommand(IReadOnlyList<DayPlan> Days, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditHours);
}

[RequireSignIn(Permission.EditLook)]
/// <param name="EnglishTitleFont">Empty for the same letters as the Arabic pages.</param>
public sealed record SaveLookCommand(
    string? Logo, PhotoUpload? Upload, string TitleFont, string TextFont, string? EnglishTitleFont, string? EnglishTextFont, Palette Colors,
    IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditLook);
}

[RequireSignIn(Permission.EditSite)]
public sealed record SaveFooterCommand(string? DesignerLink, string? Credits, IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditFooter);
}

/// <summary>Puts a part back the way the site came, with its words and photo.</summary>
[RequireSignIn(Permission.EditSite)]
public sealed record ResetPartCommand(SitePart Part) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(Part switch
    {
        SitePart.Welcome => ActivityKind.EditWelcome,
        SitePart.Dishes => ActivityKind.EditTopDishes,
        SitePart.Story => ActivityKind.EditStory,
        SitePart.Visit => ActivityKind.EditVisit,
        SitePart.Hours => ActivityKind.EditHours,
        SitePart.Look => ActivityKind.EditLook,
        SitePart.Footer => ActivityKind.EditFooter,
        _ => ActivityKind.EditWords
    });
}

internal static class SiteRules
{
    private const int MaxLinkLength = 2000;

    public static void OptionalWebAddress<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(link => string.IsNullOrWhiteSpace(link)
            || (link.Length <= MaxLinkLength && Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"))
        .WithErrorCode("link.invalid");

    public static string? OrNull(this string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

internal sealed class SaveWelcomeValidator : AbstractValidator<SaveWelcomeCommand>
{
    public SaveWelcomeValidator() => RuleFor(c => c.Photo).OptionalPhoto();
}

internal sealed class SaveDishesValidator : AbstractValidator<SaveDishesCommand>
{
    public SaveDishesValidator() => RuleFor(c => c.Count).InclusiveBetween(1, DishesPart.MaxCount).WithErrorCode("dishes.count.range");
}

internal sealed class SaveStoryValidator : AbstractValidator<SaveStoryCommand>
{
    public SaveStoryValidator()
    {
        RuleFor(c => c.Photo).OptionalPhoto();
        RuleFor(c => c.Photo).NotEmpty().WithErrorCode("photo.required").When(c => c.Upload is null);
    }
}

internal sealed class SaveVisitValidator : AbstractValidator<SaveVisitCommand>
{
    public SaveVisitValidator()
    {
        RuleFor(c => c.Phones).Must(phones => phones.Count <= VisitPart.MaxPhones).WithErrorCode("line.too-many");
        RuleForEach(c => c.Phones).Must(phone => phone.Length <= PhoneLine.MaxLength && PhoneLine.Dial(phone) is not null).WithErrorCode("line.invalid");
        RuleFor(c => c.MapLink).OptionalWebAddress();
    }
}

internal sealed class SaveLookValidator : AbstractValidator<SaveLookCommand>
{
    public SaveLookValidator()
    {
        RuleFor(c => c.Logo).OptionalPhoto();
        RuleFor(c => c.TitleFont).Must(LookPart.TitleFonts.Contains).WithErrorCode(LookErrors.UnknownFont.Code);
        RuleFor(c => c.TextFont).Must(LookPart.TextFonts.Contains).WithErrorCode(LookErrors.UnknownFont.Code);
        RuleFor(c => c.EnglishTitleFont).Must(font => font.OrNull() is null || LookPart.EnglishTitleFonts.Contains(font)).WithErrorCode(LookErrors.UnknownFont.Code);
        RuleFor(c => c.EnglishTextFont).Must(font => font.OrNull() is null || LookPart.EnglishTextFonts.Contains(font)).WithErrorCode(LookErrors.UnknownFont.Code);
    }
}

internal sealed class SaveFooterValidator : AbstractValidator<SaveFooterCommand>
{
    public SaveFooterValidator()
    {
        RuleFor(c => c.DesignerLink).OptionalWebAddress();
        RuleFor(c => c.Credits).MaximumLength(FooterPart.MaxCreditsLength).WithErrorCode("credits.too-long");
    }
}

/// <summary>Saves a part together with its words, or neither.</summary>
internal sealed class SiteEditor(ISiteContent site, WordBook book)
{
    public SiteContent Current => site.Current;

    public async Task<Result> SaveAsync(IReadOnlyList<WordEdit> words, Func<SiteContent, SiteContent> change, CancellationToken cancellationToken)
    {
        var changes = book.Check(words);
        if (changes.IsFailure) return Result.Failure(changes.Errors);

        await site.ChangeAsync(content => change(WordBook.Apply(content, changes.Value)), cancellationToken);
        return Result.Success();
    }
}

internal static class LookGuard
{
    /// <summary>Name, logo, colors and letters are for those who may change the look.</summary>
    public static bool MayOpen(this ICurrentUser me, SitePart part) => part != SitePart.Look || me.Can(Permission.EditLook);
}

internal sealed class GetPartHandler(IWordCatalog catalog, WordBook book, ISiteContent site, ICurrentUser me) : IRequestHandler<GetPartQuery, Result<EditablePart>>
{
    public Task<Result<EditablePart>> Handle(GetPartQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(me.MayOpen(request.Part)
            ? Result<EditablePart>.Success(new EditablePart(site.Current, [.. catalog.In(request.Part).Select(book.Open)]))
            : Result<EditablePart>.Failure([Error.Forbidden("forbidden")]));
}

internal sealed class SaveWelcomeHandler(SiteEditor editor, PhotoChange photo) : IRequestHandler<SaveWelcomeCommand, Result>
{
    public Task<Result> Handle(SaveWelcomeCommand request, CancellationToken cancellationToken) =>
        photo.ApplyAsync(request.Upload, request.Photo.OrNull(), editor.Current.Welcome.Photo, link =>
            editor.SaveAsync(request.Words, content => content with { Welcome = new WelcomePart(link) }, cancellationToken), cancellationToken);
}

internal sealed class SaveDishesHandler(SiteEditor editor) : IRequestHandler<SaveDishesCommand, Result>
{
    public Task<Result> Handle(SaveDishesCommand request, CancellationToken cancellationToken) =>
        editor.SaveAsync(request.Words, content => content with { Dishes = new DishesPart(request.IsShown, request.Count) }, cancellationToken);
}

internal sealed class SaveStoryHandler(SiteEditor editor, PhotoChange photo) : IRequestHandler<SaveStoryCommand, Result>
{
    public Task<Result> Handle(SaveStoryCommand request, CancellationToken cancellationToken) =>
        photo.ApplyAsync(request.Upload, request.Photo.OrNull(), editor.Current.Story.Photo, link =>
            editor.SaveAsync(request.Words, content => content with { Story = new StoryPart(request.IsShown, link!) }, cancellationToken), cancellationToken);
}

internal sealed class SaveVisitHandler(SiteEditor editor) : IRequestHandler<SaveVisitCommand, Result>
{
    public Task<Result> Handle(SaveVisitCommand request, CancellationToken cancellationToken) =>
        editor.SaveAsync(request.Words, content => content with
        {
            Visit = new VisitPart(request.IsShown, [.. request.Phones.Select(p => p.Trim())], request.MapLink.OrNull())
        }, cancellationToken);
}

internal sealed class SaveHoursHandler(SiteEditor editor) : IRequestHandler<SaveHoursCommand, Result>
{
    public async Task<Result> Handle(SaveHoursCommand request, CancellationToken cancellationToken)
    {
        var week = OpeningWeek.Plan(request.Days);
        return week.IsFailure
            ? Result.Failure(week.Errors)
            : await editor.SaveAsync(request.Words, content => content with { Hours = week.Value }, cancellationToken);
    }
}

internal sealed class SaveLookHandler(SiteEditor editor, PhotoChange photo) : IRequestHandler<SaveLookCommand, Result>
{
    public async Task<Result> Handle(SaveLookCommand request, CancellationToken cancellationToken)
    {
        var problems = request.Colors.FindProblems();
        if (problems.Count > 0) return Result.Failure(problems);

        return await photo.ApplyAsync(request.Upload, request.Logo.OrNull(), editor.Current.Look.Logo, link =>
            editor.SaveAsync(request.Words, content => content with
            {
                Look = new LookPart(link, request.TitleFont, request.TextFont, request.Colors, request.EnglishTitleFont.OrNull(), request.EnglishTextFont.OrNull())
            }, cancellationToken),
            cancellationToken);
    }
}

internal sealed class SaveFooterHandler(SiteEditor editor) : IRequestHandler<SaveFooterCommand, Result>
{
    public Task<Result> Handle(SaveFooterCommand request, CancellationToken cancellationToken) =>
        editor.SaveAsync(request.Words, content => content with
        {
            Footer = new FooterPart(request.DesignerLink.OrNull(), request.Credits?.ReplaceLineEndings("\n").Trim())
        }, cancellationToken);
}

internal sealed class ResetPartHandler(ISiteContent site, IWordCatalog catalog, PhotoChange photo, ICurrentUser me) : IRequestHandler<ResetPartCommand, Result>
{
    public async Task<Result> Handle(ResetPartCommand request, CancellationToken cancellationToken)
    {
        if (!me.MayOpen(request.Part)) return Result.Failure(Error.Forbidden("forbidden"));

        var before = site.Current;
        await site.ChangeAsync(content => Reset(WordBook.Forget(content, catalog.In(request.Part)), request.Part), cancellationToken);

        var after = site.Current;
        foreach (var (old, now) in new[] { (before.Welcome.Photo, after.Welcome.Photo), (before.Story.Photo, after.Story.Photo), (before.Look.Logo, after.Look.Logo) })
        {
            if (old != now) await photo.ForgetAsync(old);
        }

        return Result.Success();
    }

    private static SiteContent Reset(SiteContent content, SitePart part) => part switch
    {
        SitePart.Welcome => content with { Welcome = WelcomePart.Default },
        SitePart.Dishes => content with { Dishes = DishesPart.Default },
        SitePart.Story => content with { Story = StoryPart.Default },
        SitePart.Visit => content with { Visit = VisitPart.Default },
        SitePart.Hours => content with { Hours = OpeningWeek.Default },
        SitePart.Look => content with { Look = LookPart.Default },
        SitePart.Footer => content with { Footer = FooterPart.Default },
        _ => content
    };
}
