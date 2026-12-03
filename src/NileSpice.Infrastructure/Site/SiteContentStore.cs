using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;
using NileSpice.Domain.Site;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.Infrastructure.Site;

/// <summary>A part an admin changed. Parts that are still the way they came have no row.</summary>
public sealed class SitePartRow
{
    public required SitePart Part { get; init; }

    public required string Json { get; set; }
}

/// <summary>A text an admin changed, in one language.</summary>
public sealed class SiteWordRow
{
    public required WordArea Area { get; init; }

    public required string Key { get; init; }

    public required Language Language { get; init; }

    public required string Text { get; set; }
}

/// <summary>Keeps the site's content in memory and in the database. There is one for the whole site.</summary>
public sealed class SiteContentStore(IServiceScopeFactory scopes, ILogger<SiteContentStore> logger) : ISiteContent
{
    // Arabic stays readable in the database.
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly SemaphoreSlim _changing = new(1);

    public SiteContent Current { get; private set; } = SiteContent.Default;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var parts = await db.SiteParts.AsNoTracking().ToDictionaryAsync(p => p.Part, p => p.Json, cancellationToken);
        var words = await db.SiteWords.AsNoTracking().ToListAsync(cancellationToken);

        Current = new SiteContent
        {
            Welcome = Read(SitePart.Welcome, WelcomePart.Default),
            Dishes = Read(SitePart.Dishes, DishesPart.Default),
            Story = Read(SitePart.Story, StoryPart.Default),
            Visit = Read(SitePart.Visit, VisitPart.Default),
            Hours = Read(SitePart.Hours, SiteContent.Default.Hours),
            Look = Read(SitePart.Look, LookPart.Default),
            Footer = Read(SitePart.Footer, FooterPart.Default),
            Words = words.ToDictionary(w => new WordKey(w.Area, w.Key, w.Language), w => w.Text)
        };

        T Read<T>(SitePart part, T original) where T : class
        {
            if (!parts.TryGetValue(part, out var json)) return original;

            try
            {
                return JsonSerializer.Deserialize<T>(json, Options) ?? original;
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "Could not read the {Part} part of the site, so it shows the way it came", part);
                return original;
            }
        }
    }

    public async Task ChangeAsync(Func<SiteContent, SiteContent> change, CancellationToken cancellationToken)
    {
        await _changing.WaitAsync(cancellationToken);
        try
        {
            var before = Current;
            var after = change(before);

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SavePartsAsync(db, before, after, cancellationToken);
            await SaveWordsAsync(db, before.Words, after.Words, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            Current = after;
        }
        finally
        {
            _changing.Release();
        }
    }

    private static async Task SavePartsAsync(AppDbContext db, SiteContent before, SiteContent after, CancellationToken cancellationToken)
    {
        var (old, now, original) = (Write(before), Write(after), Write(SiteContent.Default));
        foreach (var (part, json) in now.Where(p => p.Value != old[p.Key]))
        {
            var row = await db.SiteParts.FindAsync([part], cancellationToken);
            if (json == original[part])
            {
                if (row is not null) db.SiteParts.Remove(row);
            }
            else if (row is not null) row.Json = json;
            else db.SiteParts.Add(new SitePartRow { Part = part, Json = json });
        }
    }

    private static async Task SaveWordsAsync(
        AppDbContext db, IReadOnlyDictionary<WordKey, string> before, IReadOnlyDictionary<WordKey, string> after, CancellationToken cancellationToken)
    {
        foreach (var key in before.Keys.Union(after.Keys).Where(key => before.GetValueOrDefault(key) != after.GetValueOrDefault(key)))
        {
            var row = await db.SiteWords.FindAsync([key.Area, key.Key, key.Language], cancellationToken);
            if (!after.TryGetValue(key, out var text))
            {
                if (row is not null) db.SiteWords.Remove(row);
            }
            else if (row is not null) row.Text = text;
            else db.SiteWords.Add(new SiteWordRow { Area = key.Area, Key = key.Key, Language = key.Language, Text = text });
        }
    }

    private static Dictionary<SitePart, string> Write(SiteContent content) => new()
    {
        [SitePart.Welcome] = JsonSerializer.Serialize(content.Welcome, Options),
        [SitePart.Dishes] = JsonSerializer.Serialize(content.Dishes, Options),
        [SitePart.Story] = JsonSerializer.Serialize(content.Story, Options),
        [SitePart.Visit] = JsonSerializer.Serialize(content.Visit, Options),
        [SitePart.Hours] = JsonSerializer.Serialize(content.Hours, Options),
        [SitePart.Look] = JsonSerializer.Serialize(content.Look, Options),
        [SitePart.Footer] = JsonSerializer.Serialize(content.Footer, Options)
    };
}
