using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Reviews;
using NileSpice.Domain.Users;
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

internal sealed class PlaceConfiguration : IEntityTypeConfiguration<Place>
{
    public const int MaxKindLength = 10;

    public void Configure(EntityTypeBuilder<Place> builder)
    {
        builder.ToTable("Places");
        builder.Property(p => p.Kind).HasConversion<string>().HasMaxLength(MaxKindLength);

        // Removed places keep their number, so a new one can take it.
        builder.HasIndex(p => new { p.Kind, p.Number }).IsUnique().HasFilter("[RemovedAt] IS NULL");
    }
}

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", table =>
        {
            table.HasCheckConstraint("CK_Bookings_Guests", $"[Guests] >= {Booking.MinGuests}");
            table.HasCheckConstraint("CK_Bookings_Times", "[EndsAt] > [StartsAt]");
        });
        builder.Property(b => b.Code).HasMaxLength(Booking.CodeLength);
        builder.HasIndex(b => b.Code).IsUnique();
        builder.Property(b => b.Note).HasMaxLength(Booking.MaxNoteLength);
        builder.HasIndex(b => b.StartsAt);
        builder.Property(b => b.Language).HasConversion<string>().HasMaxLength(10);

        // Deleting an account takes its bookings along.
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(b => b.Places).WithOne().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(b => b.Emails).WithOne(e => e.Booking).HasForeignKey(e => e.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BookingEmailConfiguration : IEntityTypeConfiguration<BookingEmail>
{
    public void Configure(EntityTypeBuilder<BookingEmail> builder)
    {
        builder.ToTable("BookingEmails");
        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.Outcome).HasConversion<string>().HasMaxLength(10);

        // The sender only ever looks for emails not done yet.
        builder.HasIndex(e => e.DueAt).HasFilter("[DoneAt] IS NULL");
    }
}

internal sealed class BookedPlaceConfiguration : IEntityTypeConfiguration<BookedPlace>
{
    public void Configure(EntityTypeBuilder<BookedPlace> builder)
    {
        builder.ToTable("BookingPlaces");
        builder.HasKey(p => new { p.BookingId, p.PlaceId });

        // Places are only ever taken off the floor, never deleted, so a booking can always name its tables.
        builder.HasOne<Place>().WithMany().HasForeignKey(p => p.PlaceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RatingConfiguration : IEntityTypeConfiguration<Rating>
{
    public void Configure(EntityTypeBuilder<Rating> builder)
    {
        builder.ToTable("Ratings", table =>
            table.HasCheckConstraint("CK_Ratings_Stars", $"[Stars] BETWEEN {Rating.MinStars} AND {Rating.MaxStars}"));
        builder.Property(r => r.Comment).HasMaxLength(Rating.MaxCommentLength);

        // One per customer. Those from deleted accounts have no customer anymore, so there may be several.
        builder.HasIndex(r => new { r.DishId, r.UserId }).IsUnique().HasFilter("[UserId] IS NOT NULL");

        // Deleting a dish takes its ratings along. Deleting an account only takes the name off them.
        builder.HasOne<Dish>().WithMany().HasForeignKey(r => r.DishId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(256);

        // People sign in with it, so no two accounts can share one.
        builder.Property(u => u.PhoneNumber).HasMaxLength(PhoneNumber.MaxLength);
        builder.HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("[PhoneNumber] IS NOT NULL");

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
