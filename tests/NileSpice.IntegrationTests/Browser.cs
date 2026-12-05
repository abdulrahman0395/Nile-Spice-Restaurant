using System.Net;
using System.Net.Http.Headers;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace NileSpice.IntegrationTests;

public sealed record Page(HttpStatusCode Status, string? Location, IHtmlDocument Html)
{
    public int Code => (int)Status;

    public string Heading => Html.QuerySelector("h1")?.TextContent.Trim() ?? "";

    public string Text => Html.Body?.TextContent ?? "";

    public string[] Errors =>
        [.. Html.QuerySelectorAll(".field__error, .form__problem").Select(e => e.TextContent.Trim()).Where(t => t.Length > 0)];
}

/// <summary>Opens pages and sends forms the way a person's browser would, one step at a time.</summary>
public sealed class Browser
{
    private readonly HttpClient _client;

    public Browser(HttpClient client, string language)
    {
        _client = client;
        _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36");
    }

    public async Task<Page> Get(string path) => await Read(await _client.GetAsync(path));

    public async Task<Page> GetFromScript(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await Read(await _client.SendAsync(request));
    }

    /// <summary>Opens <paramref name="page"/> for its anti-forgery token, then sends the form to <paramref name="action"/>.</summary>
    public async Task<Page> Send(string page, string action, params (string Name, string Value)[] fields) =>
        await SendRaw(action, [.. fields, await Token(page)]);

    /// <summary>Opens a page and presses a real button on it, so a wrong address in the page makes the test fail.</summary>
    public async Task<Page> Press(string page, string button)
    {
        var html = (await Get(page)).Html;
        var pressed = html.QuerySelectorAll("button").Single(b => b.TextContent.Trim().StartsWith(button));
        var form = pressed.Closest("form")!;
        var fields = form.QuerySelectorAll("input[name]").Append(pressed).Where(e => e.HasAttribute("name"))
            .Select(e => (e.GetAttribute("name")!, e.GetAttribute("value") ?? ""));
        return await SendRaw(form.GetAttribute("action")!, [.. fields]);
    }

    /// <summary>Opens a page with a form, changes some fields, and sends the rest the way the page filled them in.</summary>
    public Task<Page> Fill(string page, params (string Name, string Value)[] changes) => Fill(page, null, changes);

    public async Task<Page> Fill(string page, byte[]? photo, params (string Name, string Value)[] changes)
    {
        var form = (IHtmlFormElement)(await Get(page)).Html.QuerySelector("main form.form")!;
        var fields = FieldsOf(form).Where(f => changes.All(c => c.Name != f.Name)).Concat(changes);
        var action = form.GetAttribute("action")!;
        return form.GetAttribute("enctype") is null ? await SendRaw(action, [.. fields]) : await PostPhoto(action, photo, fields);
    }

    private static IEnumerable<(string Name, string Value)> FieldsOf(IHtmlFormElement form) => form.Elements.Select(e => e switch
    {
        IHtmlInputElement { Type: "file" or "submit" } => default,
        IHtmlInputElement { Type: "checkbox" or "radio", IsChecked: false } => default,
        IHtmlInputElement input => (input.Name ?? "", input.Value),
        IHtmlTextAreaElement area => (area.Name ?? "", area.Value),
        IHtmlSelectElement select => (select.Name ?? "", select.Value ?? ""),
        _ => default
    }).Where(f => f.Item1 is { Length: > 0 });

    /// <summary>Sends a form the way the script on the menu page does.</summary>
    public async Task<Page> SendFromScript(string page, string action, params (string Name, string Value)[] fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, action) { Content = Form([.. fields, await Token(page)]) };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await Read(await _client.SendAsync(request));
    }

    /// <summary>Sends a form with a photo chosen on the device. Null bytes mean the person chose nothing, which browsers send as an empty file.</summary>
    public Task<Page> SendPhoto(string page, byte[]? photo, params (string Name, string Value)[] fields) => SendPhotoTo(page, page, photo, fields);

    /// <summary>The photo on a person's own profile.</summary>
    public Task<Page> SendOwnPhoto(byte[]? photo) => SendPhotoTo("/account/profile", "/account/photo", photo);

    private async Task<Page> SendPhotoTo(string page, string action, byte[]? photo, params (string Name, string Value)[] fields)
    {
        return await PostPhoto(action, photo, fields.Append(await Token(page)));
    }

    private async Task<Page> PostPhoto(string action, byte[]? photo, IEnumerable<(string Name, string Value)> fields)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);

        var file = new ByteArrayContent(photo ?? []);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        file.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "PhotoFile", FileName = photo is null ? "\"\"" : "../../me.aspx" };
        form.Add(file);
        return await Read(await _client.PostAsync(action, form));
    }

    public async Task<HttpResponseMessage> Download(string path) => await _client.GetAsync(path);

    public Task<Page> Send(string page, params (string Name, string Value)[] fields) => Send(page, page, fields);

    public async Task<Page> SendRaw(string action, params (string Name, string Value)[] fields) =>
        await Read(await _client.PostAsync(action, Form(fields)));

    /// <param name="login">An email or a mobile number.</param>
    public Task<Page> SignIn(string login, string password, string returnUrl = "") =>
        Send("/account/sign-in", ("Login", login), ("Password", password), ("ReturnUrl", returnUrl));

    public Task<Page> Register(string email, params (string Name, string Value)[] extra) => Send("/account/register",
    [
        ("FullName", "Test Person"), ("Email", email), ("BirthDate", "1999-05-30"),
        ("Password", "correct horse"), ("ConfirmPassword", "correct horse"), .. extra
    ]);

    private async Task<(string, string)> Token(string page)
    {
        const string name = "__RequestVerificationToken";
        return (name, (await Get(page)).Html.QuerySelector($"input[name={name}]")!.GetAttribute("value")!);
    }

    private static FormUrlEncodedContent Form(params (string Name, string Value)[] fields) =>
        new(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));

    private static async Task<Page> Read(HttpResponseMessage response)
    {
        var location = response.Headers.Location;
        var path = location is { IsAbsoluteUri: true, Host: "localhost" } ? location.PathAndQuery : location?.OriginalString;
        return new Page(response.StatusCode, path, new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync()));
    }
}
