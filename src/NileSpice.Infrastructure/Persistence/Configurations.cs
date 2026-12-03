using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Dishes;
using NileSpice.Application.Site;
using NileSpice.Infrastructure.Identity;
using NileSpice.Infrastructure.Site;

namespace NileSpice.Infrastructure.Persistence;

internal sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    public void Configure(EntityTypeBuilder<Dish> builder)
    {
        builder.ToTable("Dishes");
        builder.ComplexProperty(d => d.Name, name =>
        {
            name.Property(t => t.English).HasColumnName("Name");
            name.Property(t => t.Arabic).HasColumnName("NameAr");
        });
        builder.ComplexProperty(d => d.Ingredients, ingredients =>
        {
            ingredients.Property(t => t.English).HasColumnName("Ingredients");
            ingredients.Property(t => t.Arabic).HasColumnName("IngredientsAr");
        });
        builder.HasOne<Course>().WithMany().HasForeignKey(d => d.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.ComplexProperty(c => c.Name, name =>
        {
            name.Property(t => t.English).HasColumnName("Name").HasMaxLength(Course.MaxNameLength);
            name.Property(t => t.Arabic).HasColumnName("NameAr").HasMaxLength(Course.MaxNameLength);
        });
    }
}

internal sealed class DishRatingConfiguration : IEntityTypeConfiguration<DishRating>
{
    public void Configure(EntityTypeBuilder<DishRating> builder)
    {
        builder.ToTable("DishRatings", table =>
            table.HasCheckConstraint("CK_DishRatings_Stars", $"[Stars] BETWEEN {DishRating.MinStars} AND {DishRating.MaxStars}"));
        builder.HasKey(r => new { r.DishId, r.UserId });
        builder.HasOne<Dish>().WithMany().HasForeignKey(r => r.DishId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(256);

        // Saving a user never changes these two. The database sets the first; the activity log sets the second.
        builder.Property(u => u.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()").Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        builder.Property(u => u.LastSignInAt).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
    }
}

internal sealed class SitePartConfiguration : IEntityTypeConfiguration<SitePartRow>
{
    public void Configure(EntityTypeBuilder<SitePartRow> builder)
    {
        builder.ToTable("SiteParts");
        builder.HasKey(p => p.Part);
        builder.Property(p => p.Part).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class SiteWordConfiguration : IEntityTypeConfiguration<SiteWordRow>
{
    private const int MaxKeyLength = 400;

    public void Configure(EntityTypeBuilder<SiteWordRow> builder)
    {
        builder.ToTable("SiteWords");
        builder.HasKey(w => new { w.Area, w.Key, w.Language });
        builder.Property(w => w.Area).HasConversion<string>().HasMaxLength(10);
        builder.Property(w => w.Language).HasConversion<string>().HasMaxLength(10);
        builder.Property(w => w.Text).HasMaxLength(WordErrors.MaxLength);

        // Two texts may differ only in a capital letter, such as "Photo" and "photo".
        builder.Property(w => w.Key).HasMaxLength(MaxKeyLength).UseCollation("Latin1_General_100_BIN2");
    }
}

internal sealed class ActivityEntryConfiguration : IEntityTypeConfiguration<ActivityEntry>
{
    public void Configure(EntityTypeBuilder<ActivityEntry> builder)
    {
        builder.ToTable("Activities");
        builder.Property(a => a.Kind).HasConversion<string>().HasMaxLength(ActivityEntry.MaxShortLength);
        builder.Property(a => a.Email).HasMaxLength(ActivityEntry.MaxTextLength);
        builder.Property(a => a.Subject).HasMaxLength(ActivityEntry.MaxTextLength);
        foreach (var name in new[] { nameof(ActivityEntry.Method), nameof(ActivityEntry.Reason), nameof(ActivityEntry.IpAddress), nameof(ActivityEntry.Device) })
        {
            builder.Property(name).HasMaxLength(ActivityEntry.MaxShortLength);
        }

        builder.HasIndex(a => a.At);
        builder.HasIndex(a => a.UserId);
    }
}
