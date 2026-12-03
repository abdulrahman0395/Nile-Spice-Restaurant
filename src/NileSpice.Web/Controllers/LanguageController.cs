using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace NileSpice.Web.Controllers;

public sealed class LanguageController : Controller
{
    [HttpPost("/language")]
    public IActionResult Change(string? language, string? returnUrl)
    {
        if (language is "en" or "ar")
        {
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("en", language)),
                new CookieOptions
                {
                    MaxAge = TimeSpan.FromDays(365),
                    IsEssential = true,
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = Request.IsHttps
                });
        }

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
}
