using System.Reflection;
using NileSpice.Application.Abstractions.Messaging;
using NileSpice.Domain.Dishes;
using NileSpice.Infrastructure.Persistence;

namespace NileSpice.UnitTests;

/// <summary>Clean architecture: dependencies only point inwards.</summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Dish).Assembly;
    private static readonly Assembly Application = typeof(ISender).Assembly;
    private static readonly Assembly Infrastructure = typeof(AppDbContext).Assembly;

    private static string[] Uses(Assembly assembly) => [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];

    [Fact]
    public void Domain_uses_nothing_but_the_base_library() =>
        Assert.All(Uses(Domain), name => Assert.StartsWith("System.", name));

    [Fact]
    public void Application_does_not_know_the_database_the_web_or_Identity() =>
        Assert.DoesNotContain(Uses(Application), name =>
            name is "NileSpice.Infrastructure" or "NileSpice.Web"
            || name.StartsWith("Microsoft.EntityFrameworkCore")
            || name.StartsWith("Microsoft.AspNetCore")
            || name.StartsWith("Microsoft.Extensions.Identity"));

    [Fact]
    public void Infrastructure_does_not_know_the_web_project() => Assert.DoesNotContain("NileSpice.Web", Uses(Infrastructure));

    [Fact]
    public void Controllers_do_not_touch_the_database()
    {
        var controllers = typeof(Program).Assembly.GetTypes().Where(t => t.Name.EndsWith("Controller"));

        var needs = controllers.SelectMany(t => t.GetConstructors()).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType.Namespace);

        Assert.DoesNotContain(needs, ns => ns is "NileSpice.Infrastructure.Persistence" or "NileSpice.Domain.Dishes" || ns!.StartsWith("Microsoft.AspNetCore.Identity"));
    }
}
