using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NileSpice.Application.Abstractions;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Application.Bookings;
using NileSpice.Application.Messaging;
using NileSpice.Application.People;
using NileSpice.Application.Site;

namespace NileSpice.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddScoped<ISender, Sender>();
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        services.AddScoped<PhotoChange>();
        services.AddScoped<WordBook>();
        services.AddScoped<SiteEditor>();
        services.AddScoped<PeopleGuard>();
        services.AddScoped<IBookingMail, BookingMail>();

        // Order matters: log everything, then check permission, then check input, then add to the history.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ActivityBehavior<,>));

        var handlers =
            from type in assembly.GetTypes()
            where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
            select (contract, type);

        foreach (var (contract, type) in handlers) services.AddScoped(contract, type);

        return services;
    }
}
