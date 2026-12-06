using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Staff;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;

namespace NileSpice.Web.Controllers;

[Route("staff")]
[Authorize(Policy = nameof(Permission.SeeStaffPages))]
public sealed class StaffController(ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, ISiteContent site)
    : AppController(sender, text, errors)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var summary = await Sender.Send(new GetStaffSummaryQuery(site.Current.Dishes.Count), cancellationToken);
        return summary.IsSuccess ? View(summary.Value) : Forbid();
    }
}
