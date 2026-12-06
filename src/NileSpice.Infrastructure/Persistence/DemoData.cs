using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NileSpice.Application.Abstractions.Identity;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Users;

namespace NileSpice.Infrastructure.Persistence;

internal static class DemoData
{
    // The names of the courses the database update makes.
    private const string Starters = "Starters";
    private const string MainDishes = "Main dishes";
    private const string Desserts = "Desserts";
    private const string Drinks = "Drinks";

    private static readonly (DishDetails Details, string Course)[] Dishes =
    [
        Dish("Koshari", "كشري", 85, MainDishes, "koshari",
            "Rice, lentils, macaroni, chickpeas, crispy onions, spiced tomato sauce",
            "رز وعدس ومكرونة وحمص وبصل مقرمش وصلصة طماطم بالتوابل"),
        Dish("Molokhia", "ملوخية", 140, MainDishes, "molokhia",
            "Jute leaves, garlic, coriander, chicken broth, rice on the side",
            "ملوخية خضرا وتوم وكسبرة وشوربة فراخ، ومعاها رز"),
        Dish("Feteer meshaltet", "فطير مشلتت", 120, Desserts, "feteer",
            "Flour, ghee, honey and black molasses for dipping",
            "دقيق وسمنة بلدي، ومعاه عسل نحل وعسل إسود"),
        Dish("Hawawshi", "حواوشي", 95, MainDishes, "hawawshi",
            "Baladi bread, minced beef, onion, green pepper, chilli",
            "عيش بلدي ولحمة مفرومة وبصل وفلفل أخضر وشطة"),
        Dish("Ful medames", "فول مدمس", 60, Starters, "ful",
            "Fava beans, cumin, lemon, tahini, eggs, baladi bread",
            "فول وكمون ولمون وطحينة وبيض وعيش بلدي"),
        Dish("Kofta", "كفتة", 180, MainDishes, "kofta",
            "Charcoal-grilled minced beef, parsley, onion, tahini",
            "لحمة مفرومة مشوية على الفحم وبقدونس وبصل وطحينة"),
        Dish("Hamam mahshi", "حمام محشي", 260, MainDishes, "hamam-mahshi",
            "Pigeon, green wheat, onion, cinnamon",
            "حمام وفريك وبصل وقرفة"),
        Dish("Macarona bechamel", "مكرونة بشاميل", 130, MainDishes, "macarona-bechamel",
            "Penne, minced beef, tomato, bechamel",
            "مكرونة قلم ولحمة مفرومة وطماطم وبشاميل"),
        Dish("Om Ali", "أم علي", 75, Desserts, "om-ali",
            "Pastry, milk, cream, pistachio, almond, raisins",
            "رقاق ولبن وقشطة وفستق ولوز وزبيب"),
        Dish("Basbousa", "بسبوسة", 55, Desserts, "basbousa",
            "Semolina, yogurt, ghee, sugar syrup, walnut",
            "سميد وزبادي وسمنة وشربات وعين جمل"),
        Dish("Karkadeh", "كركديه", 35, Drinks, "karkadeh",
            "Hibiscus flowers and sugar, served hot or iced",
            "ورد كركديه وسكر، سخن أو ساقع")
    ];

    public static async Task SeedAsync(AppDbContext db, IUserAccounts accounts, bool withPeople, CancellationToken cancellationToken)
    {
        if (!await db.Dishes.AnyAsync(cancellationToken))
        {
            await AddDishesAsync(db, cancellationToken);
        }
        else
        {
            await AddMissingArabicAsync(db, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (!withPeople) return;

        // Nobody knows the staff's passwords. An owner can give them new ones.
        await Add("Mariam Adel", "mariam@nilespice.test", RandomPassword(), Roles.Manager, new DateOnly(1996, 7, 2));
        await Add("Youssef Nabil", "youssef@nilespice.test", RandomPassword(), Roles.Chef, new DateOnly(1993, 11, 21));
        await Add("Salma Fathy", "salma@nilespice.test", RandomPassword(), Roles.Host, new DateOnly(2000, 1, 9));
        await Add("Omar Saeed", "omar@nilespice.test", RandomPassword(), Roles.Waiter, new DateOnly(2001, 4, 17));
        await Add("Demo Customer", "customer@nilespice.test", "Guest123!", Roles.Customer, new DateOnly(1998, 5, 30));

        Task Add(string name, string email, string password, string role, DateOnly birthDate) =>
            accounts.CreateAsync(new NewUser(name, email, birthDate, null, role), password, cancellationToken);
    }

    private static string RandomPassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private static async Task AddDishesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        // An admin may have renamed or deleted the courses before there were any dishes.
        var courses = await db.Courses.OrderBy(c => c.Position).ToListAsync(cancellationToken);
        if (courses.Count == 0)
        {
            courses.Add(Course.Create(new LocalizedText(MainDishes), 1).Value);
            db.Courses.AddRange(courses);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.Dishes.AddRange(Dishes.Select(sample =>
        {
            var course = courses.Find(c => c.Name.English == sample.Course) ?? courses[0];
            return Domain.Dishes.Dish.Create(sample.Details with { CourseId = course.Id }).Value;
        }));
    }

    /// <summary>Sample dishes saved before the Arabic version existed get their Arabic text. Other dishes are left alone.</summary>
    private static async Task AddMissingArabicAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        foreach (var dish in await db.Dishes.ToListAsync(cancellationToken))
        {
            var sample = Dishes.Select(d => d.Details).SingleOrDefault(d => d.Photo == dish.Photo
                && d.Name.English == dish.Name.English && d.Ingredients.English == dish.Ingredients.English);
            if (sample is null || dish.Name.Arabic is not null || dish.Ingredients.Arabic is not null) continue;

            dish.Update(new DishDetails(sample.Name, sample.Ingredients, dish.Price, dish.CourseId, dish.Photo));
        }
    }

    private static (DishDetails Details, string Course) Dish(string name, string nameAr, int price, string course, string photo, string ingredients, string ingredientsAr) =>
        (new DishDetails(new LocalizedText(name, nameAr), new LocalizedText(ingredients, ingredientsAr), price, CourseId: 0, $"/img/dishes/{photo}.jpg"), course);
}
