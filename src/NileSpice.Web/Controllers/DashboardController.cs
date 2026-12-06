using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Dashboard;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Models;

namespace NileSpice.Web.Controllers;

/// <summary>Who uses the site and what they did. For admins only.</summary>
[Route("dashboard")]
[Authorize(Policy = nameof(Permission.SeeDashboard))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(
    ISender sender, IStringLocalizer<UiText> text, IStringLocalizer<ErrorText> errors, TimeProvider clock)
    : AppController(sender, text, errors)
{
    private const int ChartDays = 14;
    private const int RecentCount = 8;
    private const int LatestPeople = 5;

    private DateOnly Today => CairoTime.DateOf(clock.GetUtcNow());

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var summary = await Sender.Send(new GetDashboardQuery(ChartDays, RecentCount, LatestPeople), cancellationToken);
        return summary.IsSuccess ? View(summary.Value) : Forbid();
    }

    [HttpGet("users")]
    [Authorize(Policy = nameof(Permission.SeePeople))]
    public async Task<IActionResult> Users(UserFilterForm filter, int page, CancellationToken cancellationToken)
    {
        var users = await Sender.Send(new ListUsersQuery(filter.ToFilter(Today), page), cancellationToken);
        return users.IsSuccess ? View(new UsersPage(users.Value, filter)) : Forbid();
    }

    [HttpGet("users/{id:guid}")]
    [Authorize(Policy = nameof(Permission.SeePeople))]
    public async Task<IActionResult> Person(Guid id, int page, CancellationToken cancellationToken)
    {
        var person = await Sender.Send(new GetUserActivityQuery(id, page), cancellationToken);
        return person.IsSuccess ? View(person.Value) : Refusal(person) ?? BadRequest();
    }

    [HttpGet("activity")]
    [Authorize(Policy = nameof(Permission.SeeActivity))]
    public async Task<IActionResult> Activity(ActivityFilterForm filter, int page, CancellationToken cancellationToken)
    {
        var entries = await Sender.Send(new ListActivityQuery(filter.ToFilter(Today), page), cancellationToken);
        return entries.IsSuccess ? View(new ActivityPage(entries.Value, filter)) : Forbid();
    }
}
