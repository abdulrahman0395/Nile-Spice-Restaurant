using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Accounts;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;

namespace NileSpice.Infrastructure.Identity;

public static class ExternalProviders
{
    public const string Google = GoogleDefaults.AuthenticationScheme;

    internal const string PhotoClaim = "urn:nilespice:photo";

    internal const string EmailConfirmedClaim = "urn:nilespice:email-confirmed";

    public static readonly IReadOnlyList<string> Names = [Google];

    /// <summary>Turns on each provider that has its keys in the settings and leaves the others off.</summary>
    internal static void AddExternalProviders(this IServiceCollection services, IConfiguration configuration, string failurePath)
    {
        var authentication = services.AddAuthentication();

        var google = configuration.GetSection("Authentication:Google");
        if (HasKeys(google, "ClientId", "ClientSecret"))
        {
            authentication.AddGoogle(options =>
            {
                options.ClientId = google["ClientId"]!;
                options.ClientSecret = google["ClientSecret"]!;
                options.ClaimActions.MapJsonKey(PhotoClaim, "picture");
                options.ClaimActions.MapJsonKey(EmailConfirmedClaim, "email_verified");
                Harden(options, failurePath);
            });
        }
    }

    private static bool HasKeys(IConfigurationSection section, params string[] keys) =>
        keys.All(key => !string.IsNullOrWhiteSpace(section[key]));

    private static void Harden(OAuthOptions options, string failurePath)
    {
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;

        // For example, the person pressed Cancel on Google's page.
        options.Events.OnRemoteFailure = async context =>
        {
            // Identity keeps the id here when a signed-in person was connecting the account instead of signing in with it.
            string? connecting = null;
            context.Properties?.Items.TryGetValue("XsrfId", out connecting);
            var action = Guid.TryParse(connecting, out var userId)
                ? new TrackedAction(ActivityKind.ConnectLogin, userId, Method: context.Scheme.Name)
                : new TrackedAction(ActivityKind.SignIn, Method: context.Scheme.Name);
            await context.HttpContext.RequestServices.GetRequiredService<IActivityLog>()
                .RecordAsync(action, Result.Failure(AccountErrors.ExternalFailed));

            context.Response.Redirect(failurePath);
            context.HandleResponse();
        };
    }
}

/// <summary>Prepares the trip to Google's sign-in page.</summary>
public sealed class ExternalChallenge
{
    private readonly SignInManager<ApplicationUser> _signIn;

    public ExternalChallenge(SignInManager<ApplicationUser> signIn) => _signIn = signIn;

    public AuthenticationProperties Prepare(string provider, string returnPath, Guid? connectToUserId = null) =>
        _signIn.ConfigureExternalAuthenticationProperties(provider, returnPath, connectToUserId?.ToString());
}
