using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Dashboard;
using NileSpice.Application.Site;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Site;
using NileSpice.Web.Localization;

namespace NileSpice.Web.Models;

public sealed class WordInput
{
    public string Key { get; set; } = "";

    public string? English { get; set; }

    public string? Arabic { get; set; }
}

/// <summary>A form that edits one part of the site. Every part has words.</summary>
public abstract class PartForm
{
    public abstract SitePart Part { get; }

    public List<WordInput> Words { get; set; } = [];

    /// <summary>The page sends exactly the words that belong to its part. Anything else didn't come from the page.</summary>
    public bool HasItsOwnWords() => Words.Select(w => w.Key).SequenceEqual(PartWords.Of(Part).Select(w => w.Key));

    public IReadOnlyList<WordEdit> ToEdits() => [.. Words.Select(w => new WordEdit(WordArea.Page, w.Key, w.English, w.Arabic))];

    protected static List<WordInput> Read(EditablePart part) =>
        [.. part.Words.Select(w => new WordInput { Key = w.Original.Key, English = w.English, Arabic = w.Arabic })];
}

public sealed class WelcomeForm : PartForm, IPhotoForm
{
    public override SitePart Part => SitePart.Welcome;

    public IFormFile? PhotoFile { get; set; }

    public string? Photo { get; set; }

    public bool TakesLink => true;

    public SaveWelcomeCommand ToCommand() => new(Photo, this.Upload(), ToEdits());

    public static WelcomeForm From(EditablePart part) => new() { Photo = part.Content.Welcome.Photo, Words = Read(part) };
}

public sealed class DishesForm : PartForm
{
    public override SitePart Part => SitePart.Dishes;

    public bool IsShown { get; set; }

    [Required(ErrorMessage = "Enter a number")]
    [Range(1, DishesPart.MaxCount, ErrorMessage = "Enter a number from {1} to {2}")]
    public int? Count { get; set; }

    public SaveDishesCommand ToCommand() => new(IsShown, Count!.Value, ToEdits());

    public static DishesForm From(EditablePart part) => new() { IsShown = part.Content.Dishes.IsShown, Count = part.Content.Dishes.Count, Words = Read(part) };
}

public sealed class StoryForm : PartForm, IPhotoForm
{
    public override SitePart Part => SitePart.Story;

    public bool IsShown { get; set; }

    public IFormFile? PhotoFile { get; set; }

    public string? Photo { get; set; }

    public bool TakesLink => true;

    public bool NeedsPhoto => true;

    public SaveStoryCommand ToCommand() => new(IsShown, Photo, this.Upload(), ToEdits());

    public static StoryForm From(EditablePart part) => new() { IsShown = part.Content.Story.IsShown, Photo = part.Content.Story.Photo, Words = Read(part) };
}

public sealed class VisitForm : PartForm
{
    public override SitePart Part => SitePart.Visit;

    public bool IsShown { get; set; }

    public List<string?> Phones { get; set; } = [];

    public string? MapLink { get; set; }

    /// <summary>Empty boxes are not numbers.</summary>
    public void DropEmptyPhones() => Phones.RemoveAll(string.IsNullOrWhiteSpace);

    public SaveVisitCommand ToCommand() => new(IsShown, [.. Phones.Select(p => p!)], MapLink, ToEdits());

    public static VisitForm From(EditablePart part) => new()
    {
        IsShown = part.Content.Visit.IsShown,
        Phones = [.. part.Content.Visit.Phones],
        MapLink = part.Content.Visit.MapLink,
        Words = Read(part)
    };
}

public sealed class DayInput
{
    public bool IsOpen { get; set; }

    public TimeOnly? From { get; set; }

    public TimeOnly? To { get; set; }
}

public sealed class HoursForm : PartForm
{
    public override SitePart Part => SitePart.Hours;

    public List<DayInput> Days { get; set; } = [];

    public SaveHoursCommand ToCommand() =>
        new([.. Days.Select((d, i) => new DayPlan(i < OpeningWeek.Order.Count ? OpeningWeek.Order[i] : default, d.IsOpen, d.From, d.To))], ToEdits());

    public static HoursForm From(EditablePart part) => new()
    {
        Days = [.. part.Content.Hours.Days.Select(d => new DayInput { IsOpen = d.IsOpen, From = Clock(d.OpensAt), To = Clock(d.ClosesAt) })],
        Words = Read(part)
    };

    private static TimeOnly Clock(int minutes) => new(minutes / 60 % 24, minutes % 60);
}

public sealed class LookForm : PartForm, IPhotoForm
{
    public override SitePart Part => SitePart.Look;

    public IFormFile? PhotoFile { get; set; }

    public string? Photo { get; set; }

    public bool TakesLink => true;

    public string TitleFont { get; set; } = "";

    public string TextFont { get; set; } = "";

    /// <summary>Empty when English pages use the same letters as the Arabic ones.</summary>
    public string? EnglishTitleFont { get; set; }

    public string? EnglishTextFont { get; set; }

    public string Main { get; set; } = "";

    public string Accent { get; set; } = "";

    public string Second { get; set; } = "";

    public string Soft { get; set; } = "";

    public string Ink { get; set; } = "";

    public SaveLookCommand ToCommand() => new(
        Photo, this.Upload(), TitleFont, TextFont, EnglishTitleFont, EnglishTextFont, new Palette(Lower(Main), Lower(Accent), Lower(Second), Lower(Soft), Lower(Ink)), ToEdits());

    public static LookForm From(EditablePart part)
    {
        var look = part.Content.Look;
        return new LookForm
        {
            Photo = look.Logo,
            TitleFont = look.TitleFont,
            TextFont = look.TextFont,
            EnglishTitleFont = look.EnglishTitleFont,
            EnglishTextFont = look.EnglishTextFont,
            Main = look.Colors.Main,
            Accent = look.Colors.Accent,
            Second = look.Colors.Second,
            Soft = look.Colors.Soft,
            Ink = look.Colors.Ink,
            Words = Read(part)
        };
    }

    private static string Lower(string? color) => (color ?? "").Trim().ToLowerInvariant();
}

public sealed class FooterForm : PartForm
{
    public override SitePart Part => SitePart.Footer;

    public string? DesignerLink { get; set; }

    public string? Credits { get; set; }

    /// <summary>Text that is still the list the site came with isn't saved, so it stays up to date.</summary>
    public SaveFooterCommand ToCommand(string original)
    {
        var typed = (Credits ?? "").ReplaceLineEndings("\n").Trim();
        return new SaveFooterCommand(DesignerLink, typed == original ? null : typed, ToEdits());
    }

    public static FooterForm From(EditablePart part, string original) => new()
    {
        DesignerLink = part.Content.Footer.DesignerLink,
        Credits = part.Content.Footer.Credits ?? original,
        Words = Read(part)
    };
}

public sealed class EmailsForm : PartForm
{
    public override SitePart Part => SitePart.Emails;

    public SaveWordsCommand ToCommand() => new(ToEdits());

    public static EmailsForm From(EditablePart part) => new() { Words = Read(part) };
}

/// <summary>The booking emails' edit pages, by the end of their address.</summary>
public static class BookingEmailPages
{
    public static readonly IReadOnlyList<(string Slug, SitePart Part)> All =
    [
        ("booked", SitePart.BookedEmail), ("reminder", SitePart.ReminderEmail), ("cancelled", SitePart.CancelledEmail),
        ("restaurant-cancelled", SitePart.RestaurantCancelledEmail), ("nobody-came", SitePart.NobodyCameEmail)
    ];

    public static SitePart? PartOf(string? slug) => All.Where(page => page.Slug == slug).Select(page => (SitePart?)page.Part).FirstOrDefault();

    /// <summary>Its name, and when it goes out.</summary>
    public static (string Name, string About) Describe(IStringLocalizer<UiText> text, SitePart part) => part switch
    {
        SitePart.BookedEmail => (text["Booking confirmed"], text["Sent as soon as someone books."]),
        SitePart.ReminderEmail => (text["Reminder"], text["Sent three hours before the booking."]),
        SitePart.CancelledEmail => (text["Cancelled as asked"], text["Sent when the guest cancels, or asks you to."]),
        SitePart.RestaurantCancelledEmail => (text["Cancelled by you"], text["Sent when you cancel a booking yourselves."]),
        _ => (text["Nobody came"], text["Sent half an hour after the start when nobody came."])
    };
}

public sealed class BookingEmailForm : PartForm
{
    public string Slug { get; set; } = "";

    // An address that names no email is turned away before anything reads this.
    public override SitePart Part => BookingEmailPages.PartOf(Slug) ?? SitePart.BookedEmail;

    public SaveWordsCommand ToCommand() => new(ToEdits());

    public static BookingEmailForm From(string slug, EditablePart part) => new() { Slug = slug, Words = Read(part) };
}

public sealed class WordForm
{
    public WordArea Area { get; set; }

    public string Key { get; set; } = "";

    public string? English { get; set; }

    public string? Arabic { get; set; }

    [BindNever]
    [ValidateNever]
    public Word Original { get; set; } = null!;

    [BindNever]
    [ValidateNever]
    public bool IsChanged { get; set; }

    public WordEdit ToEdit() => new(Area, Key, English, Arabic);

    public static WordForm From(EditableWord word) => new()
    {
        Area = word.Original.Area,
        Key = word.Original.Key,
        English = word.English,
        Arabic = word.Arabic,
        Original = word.Original,
        IsChanged = word.IsChanged
    };
}

public sealed record WordsPage(PagedList<EditableWord> List, string? Search, bool OnlyChanged);
