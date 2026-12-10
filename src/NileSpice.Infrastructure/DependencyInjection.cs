using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Application.Bookings;
using NileSpice.Application.Dashboard;
using NileSpice.Application.Menu;
using NileSpice.Application.Reviews;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Reviews;
using NileSpice.Infrastructure.Activities;
using NileSpice.Infrastructure.Email;
using NileSpice.Infrastructure.Identity;
using NileSpice.Infrastructure.Persistence;
using NileSpice.Infrastructure.Photos;
using NileSpice.Infrastructure.Site;

namespace NileSpice.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment, string externalFailurePath)
    {
        var connection = configuration.GetConnectionString("NileSpice")
            ?? throw new InvalidOperationException("Connection string 'NileSpice' is missing from the settings.");

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connection));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IDishRepository, DishRepository>();
        services.AddScoped<IRatingRepository, RatingRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<IPlaceRepository, PlaceRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBookingReader, BookingReader>();
        services.AddScoped<IMenuReader, MenuReader>();
        services.AddScoped<IReviewReader, ReviewReader>();
        services.AddScoped<DatabaseInitializer>();

        services.AddSingleton<SiteContentStore>();
        services.AddSingleton<ISiteContent>(provider => provider.GetRequiredService<SiteContentStore>());

        services.Configure<PhotoOptions>(configuration.GetSection("Photos"));
        services.AddSingleton<PhotoFolder>();
        services.AddScoped<IPhotoStore, PhotoStore>();

        services.AddSingleton<IActivityLog, ActivityLog>();
        services.AddScoped<IDashboardReader, DashboardReader>();
        services.AddHostedService<ActivityCleanup>();
        services.Configure<ActivityOptions>(configuration.GetSection("Activity"));

        services.Configure<DatabaseOptions>(configuration.GetSection("Database"));
        services.Configure<FirstAdminOptions>(configuration.GetSection("FirstAdmin"));

        AddIdentity(services);
        services.AddExternalProviders(configuration, externalFailurePath);
        AddEmail(services, configuration, environment);
        return services;
    }

    private static void AddIdentity(IServiceCollection services)
    {
        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = "";

                // Length is what makes a password strong, so there are no symbol or capital letter rules.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddUserStore<AccountStore>()
            .AddUserValidator<UniquePhoneValidator>()
            .AddClaimsPrincipalFactory<AccountClaims>()
            .AddDefaultTokenProviders();

        // Every page checks the account first, so a deleted account or a changed password ends other sessions at once.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<ISignInService, SignInService>();
        services.AddScoped<IPasswordRecovery, PasswordRecovery>();
        services.AddScoped<IExternalLogins, ExternalLogins>();
        services.AddScoped<ExternalChallenge>();
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("Email");
        services.Configure<EmailOptions>(section);
        services.AddScoped<IAccountEmails, AccountEmails>();
        services.AddHostedService<BookingMailer>();

        if (!string.IsNullOrWhiteSpace(section["Host"])) services.AddScoped<IEmailSender, SmtpEmailSender>();
        else if (environment.IsDevelopment()) services.AddScoped<IEmailSender, FolderEmailSender>();
        else services.AddScoped<IEmailSender, MissingEmailSender>();
    }
}
