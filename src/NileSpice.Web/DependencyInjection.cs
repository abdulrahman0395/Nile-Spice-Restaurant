using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.WebEncoders;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Common;
using NileSpice.Domain.Users;
using NileSpice.Web.Emails;
using NileSpice.Web.Identity;
using NileSpice.Web.Localization;
using NileSpice.Web.Tickets;

namespace NileSpice.Web;

public static class DependencyInjection
{
    public static IServiceCollection AddWeb(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<PhotoCredits>();
        AddLanguages(services);
        AddMvc(services);
        AddAccess(services, environment);
        PdfSetup.Configure();
        services.AddScoped<SiteLogo>();
        services.AddScoped<TicketPdf>();
        services.AddScoped<IEmailWriter, EmailWriter>();

        services.AddOptions<SiteOptions>()
            .Bind(configuration.GetSection("Site"))
            .Validate(site => site.IsValid, "Set Site:PublicUrl to the site's address, for example https://example.com. Links in emails and the codes on booking tickets use it.")
            .ValidateOnStart();

        return services;
    }

    private static void AddLanguages(IServiceCollection services)
    {
        services.AddLocalization();
        services.AddSingleton<ResourceManagerStringLocalizerFactory>();
        services.AddSingleton<IStringLocalizerFactory, EditableLocalizerFactory>();
        services.AddSingleton<IWordCatalog, WordCatalog>();
        services.AddScoped<ITextFormat>(TextFormatFactory.Create);

        // Arabic letters stay readable in the page source instead of turning into codes.
        services.Configure<WebEncoderOptions>(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

        services.Configure<RequestLocalizationOptions>(options =>
        {
            // Only the display language changes. Numbers and dates sent by forms are always read the same way.
            options.DefaultRequestCulture = new RequestCulture("en", "en");
            options.SupportedCultures = [new CultureInfo("en")];
            options.SupportedUICultures = [new CultureInfo("en"), new CultureInfo("ar")];
            options.RequestCultureProviders = [new CookieRequestCultureProvider(), new AcceptLanguageHeaderRequestCultureProvider()];
        });
    }

    private static void AddMvc(IServiceCollection services)
    {
        services.AddRouting(options => options.LowercaseUrls = true);
        services
            .AddControllersWithViews(options =>
            {
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddDataAnnotationsLocalization(options =>
                options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UiText)));

        services.AddOptions<MvcOptions>().Configure<IStringLocalizer<UiText>>((options, text) =>
        {
            var messages = options.ModelBindingMessageProvider;
            messages.SetValueMustBeANumberAccessor(_ => text["Enter a number"]);
            messages.SetNonPropertyValueMustBeANumberAccessor(() => text["Enter a number"]);
            messages.SetAttemptedValueIsInvalidAccessor((_, _) => text["This isn't valid"]);
            messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => text["This isn't valid"]);
            messages.SetUnknownValueIsInvalidAccessor(_ => text["This isn't valid"]);
            messages.SetValueIsInvalidAccessor(_ => text["This isn't valid"]);
            messages.SetValueMustNotBeNullAccessor(_ => text["Fill this in"]);
            messages.SetMissingKeyOrValueAccessor(() => text["Fill this in"]);
        });
    }

    private static void AddAccess(IServiceCollection services, IHostEnvironment environment)
    {
        var access = services.AddAuthorizationBuilder().AddPolicy(Policies.Customer, policy => policy.RequireRole(Roles.Customer));
        foreach (var permission in Enum.GetValues<Permission>())
        {
            access.AddPolicy(permission.ToString(), policy => policy.RequireRole(Access.RolesWith(permission)));
        }

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/account/sign-in";
            options.AccessDeniedPath = "/account/denied";
            options.ReturnUrlParameter = "returnUrl";
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.Cookie.Name = "NileSpice.Account";
            options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

            var redirect = options.Events.OnRedirectToAccessDenied;
            options.Events.OnRedirectToAccessDenied = async context =>
            {
                var action = new TrackedAction(
                    ActivityKind.AccessDenied,
                    context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>().Id,
                    Subject: $"{context.Request.Method} {context.Request.Path}");
                await context.HttpContext.RequestServices.GetRequiredService<IActivityLog>()
                    .RecordAsync(action, Result.Failure(Error.Forbidden("forbidden")));
                await redirect(context);
            };
        });
    }
}
