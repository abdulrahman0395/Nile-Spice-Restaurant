using Microsoft.AspNetCore.Mvc;
using NileSpice.Application.Abstractions;

namespace NileSpice.Web.Controllers;

/// <summary>The pictures drawn for this site, in the colors an admin chose.</summary>
public sealed class ThemeController(IWebHostEnvironment environment, ISiteContent site) : Controller
{
    private static readonly Dictionary<string, string> Files = new()
    {
        ["border"] = "img/border.svg",
        ["star"] = "img/star.svg",
        ["mark"] = "img/logo/mark.svg",
        ["favicon"] = "favicon.svg"
    };

    [HttpGet("/theme/{name}.svg")]
    [ResponseCache(Duration = 365 * 24 * 60 * 60, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Picture(string name)
    {
        if (!Files.TryGetValue(name, out var file)) return NotFound();

        using var reader = new StreamReader(environment.WebRootFileProvider.GetFileInfo(file).CreateReadStream());
        return Content(Theme.Paint(await reader.ReadToEndAsync(), site.Current.Look.Colors), "image/svg+xml");
    }
}
