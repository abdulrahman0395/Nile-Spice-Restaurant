using System.Text.RegularExpressions;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Dashboard;
using NileSpice.Application.Messaging;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Site;
using NileSpice.Domain.Users;

namespace NileSpice.Application.Site;

/// <summary>What an admin typed for one text.</summary>
public sealed record WordEdit(WordArea Area, string Key, string? English, string? Arabic);

/// <summary>A text as it is now, next to how it was at first.</summary>
public sealed record EditableWord(Word Original, string? English, string? Arabic)
{
    public bool IsChanged => English != Original.English || Arabic != Original.Arabic;
}

[RequireSignIn(Permission.EditSite)]
public sealed record ListWordsQuery(string? Search, bool OnlyChanged, int Page) : IQuery<PagedList<EditableWord>>;

[RequireSignIn(Permission.EditSite)]
public sealed record GetWordQuery(WordArea Area, string Key) : IQuery<EditableWord>;

[RequireSignIn(Permission.EditSite)]
public sealed record SaveWordsCommand(IReadOnlyList<WordEdit> Words) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditWords, Subject: Words.Count == 1 ? Words[0].English ?? Words[0].Arabic : null);
}

/// <summary>Puts back the text the site came with.</summary>
[RequireSignIn(Permission.EditSite)]
public sealed record ResetWordCommand(WordArea Area, string Key) : ICommand, ITracked
{
    public TrackedAction Describe(Result result) => new(ActivityKind.EditWords, Subject: Area == WordArea.Page ? Key : null);
}

public static class WordErrors
{
    public const int MaxLength = 1000;

    public static readonly Error NotFound = Error.NotFound("word.not-found");
    public static readonly Error Required = new("word.required");
    public static readonly Error TooLong = new("word.too-long");
    public static readonly Error Placeholders = new("word.placeholders");
}

/// <summary>One text in one language. A null text means the one the site came with.</summary>
internal sealed record WordChange(WordKey Key, string? Text);

/// <summary>Reads and checks texts, so nothing an admin types here can break a page.</summary>
internal sealed partial class WordBook(IWordCatalog catalog, ISiteContent site, ICurrentUser me)
{
    /// <summary>The name and the other texts of the look are only for those who may change the look.</summary>
    public bool MayEdit(Word word) => me.Can(Permission.EditLook) || !catalog.In(SitePart.Look).Contains(word);

    public EditableWord Open(Word word) => new(word, Now(word, Language.English, word.English), Now(word, Language.Arabic, word.Arabic));

    /// <summary>Every problem there is, or what has to change.</summary>
    public Result<IReadOnlyList<WordChange>> Check(IReadOnlyList<WordEdit> edits)
    {
        List<Error> errors = [];
        List<WordChange> changes = [];
        for (var i = 0; i < edits.Count; i++)
        {
            var edit = edits[i];
            if (catalog.Find(edit.Area, edit.Key) is not { } word || !MayEdit(word)) return WordErrors.NotFound;

            Check(word, Language.English, word.English, edit.English, $"Words[{i}].English");
            Check(word, Language.Arabic, word.Arabic, edit.Arabic, $"Words[{i}].Arabic");
        }

        return errors.Count > 0 ? Result<IReadOnlyList<WordChange>>.Failure(errors) : changes;

        void Check(Word word, Language language, string? original, string? typed, string field)
        {
            if (original is null) return;

            var text = (typed ?? "").ReplaceLineEndings("\n").Trim();
            if (FindProblem(word, original, text) is { } problem) errors.Add(problem with { Field = field });
            else changes.Add(new WordChange(new WordKey(word.Area, word.Key, language), text == original ? null : text));
        }
    }

    public static SiteContent Apply(SiteContent content, IReadOnlyList<WordChange> changes)
    {
        var words = new Dictionary<WordKey, string>(content.Words);
        foreach (var (key, text) in changes)
        {
            if (text is null) words.Remove(key);
            else words[key] = text;
        }

        return content with { Words = words };
    }

    public static SiteContent Forget(SiteContent content, IEnumerable<Word> words) =>
        Apply(content, [.. words.SelectMany(w => new[] { Language.English, Language.Arabic }.Select(l => new WordChange(new WordKey(w.Area, w.Key, l), null)))]);

    private static Error? FindProblem(Word word, string original, string text)
    {
        if (text.Length == 0) return word.CanBeEmpty ? null : WordErrors.Required;
        if (text.Length > WordErrors.MaxLength) return WordErrors.TooLong;

        // {0} stands for something the page puts in, such as a price. Without the same ones, the page would break or say the wrong thing.
        var kept = Placeholder().Matches(text).Select(m => m.Value).ToHashSet();
        var needed = Placeholder().Matches(original).Select(m => m.Value).ToHashSet();
        var hasOthers = Placeholder().Replace(text, "").AsSpan().ContainsAny('{', '}');
        return kept.SetEquals(needed) && !hasOthers ? null : WordErrors.Placeholders;
    }

    private string? Now(Word word, Language language, string? original) =>
        original is null ? null : site.Current.Words.GetValueOrDefault(new WordKey(word.Area, word.Key, language), original);

    [GeneratedRegex("{[0-9]}")]
    private static partial Regex Placeholder();
}

internal sealed class ListWordsHandler(IWordCatalog catalog, WordBook book) : IRequestHandler<ListWordsQuery, Result<PagedList<EditableWord>>>
{
    public Task<Result<PagedList<EditableWord>>> Handle(ListWordsQuery request, CancellationToken cancellationToken)
    {
        var words = catalog.All.Where(book.MayEdit).Select(book.Open);
        if (request.OnlyChanged) words = words.Where(w => w.IsChanged);
        if (request.Search?.Trim() is { Length: > 0 } search)
        {
            words = words.Where(w => new[] { w.English, w.Arabic, w.Original.English, w.Original.Arabic }
                .Any(text => text?.Contains(search, StringComparison.OrdinalIgnoreCase) == true));
        }

        var found = words.ToList();
        var page = Math.Clamp(request.Page, 1, PagedList<EditableWord>.CountPages(found.Count, Paging.Size));
        var items = found.Skip((page - 1) * Paging.Size).Take(Paging.Size).ToList();
        return Task.FromResult(Result<PagedList<EditableWord>>.Success(new PagedList<EditableWord>(items, page, Paging.Size, found.Count)));
    }
}

internal sealed class GetWordHandler(IWordCatalog catalog, WordBook book) : IRequestHandler<GetWordQuery, Result<EditableWord>>
{
    public Task<Result<EditableWord>> Handle(GetWordQuery request, CancellationToken cancellationToken)
    {
        Result<EditableWord> result = catalog.Find(request.Area, request.Key) is { } word && book.MayEdit(word) ? book.Open(word) : WordErrors.NotFound;
        return Task.FromResult(result);
    }
}

internal sealed class SaveWordsHandler(SiteEditor editor) : IRequestHandler<SaveWordsCommand, Result>
{
    public Task<Result> Handle(SaveWordsCommand request, CancellationToken cancellationToken) =>
        editor.SaveAsync(request.Words, content => content, cancellationToken);
}

internal sealed class ResetWordHandler(IWordCatalog catalog, ISiteContent site, WordBook book) : IRequestHandler<ResetWordCommand, Result>
{
    public async Task<Result> Handle(ResetWordCommand request, CancellationToken cancellationToken)
    {
        if (catalog.Find(request.Area, request.Key) is not { } word || !book.MayEdit(word)) return Result.Failure(WordErrors.NotFound);

        await site.ChangeAsync(content => WordBook.Forget(content, [word]), cancellationToken);
        return Result.Success();
    }
}
