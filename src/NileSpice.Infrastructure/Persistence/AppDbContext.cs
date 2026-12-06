using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Abstractions;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Reviews;
using NileSpice.Infrastructure.Identity;
using NileSpice.Infrastructure.Site;

namespace NileSpice.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork
{
    public DbSet<Dish> Dishes => Set<Dish>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Rating> Ratings => Set<Rating>();

    public DbSet<Place> Places => Set<Place>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<ActivityEntry> Activities => Set<ActivityEntry>();

    public DbSet<SitePartRow> SiteParts => Set<SitePartRow>();

    public DbSet<SiteWordRow> SiteWords => Set<SiteWordRow>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);
}
