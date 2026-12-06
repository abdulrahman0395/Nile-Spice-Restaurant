using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;
using NileSpice.Domain.Reviews;
using NileSpice.Domain.Restaurant;
using NileSpice.Domain.Users;

namespace NileSpice.UnitTests;

public class DomainTests
{
    private static DishDetails Details(
        string name = "Koshari", string? nameAr = "كشري", string ingredients = "Rice", int price = 85, string photo = "/img/a.jpg") =>
        new(new LocalizedText(name, nameAr), new LocalizedText(ingredients), price, 2, photo);

    [Fact]
    public void A_valid_dish_is_created()
    {
        var dish = Dish.Create(Details()).Value;

        Assert.Equal(("Koshari", "كشري", 85, 2), (dish.Name.English, dish.Name.Arabic, dish.Price, dish.CourseId));
    }

    public static TheoryData<DishDetails, string> BadDishes => new()
    {
        { Details(name: " "), "dish.name.required" },
        { Details(name: new string('a', 121)), "dish.name.too-long" },
        { Details(nameAr: new string('ك', 121)), "dish.name.too-long" },
        { Details(ingredients: ""), "dish.ingredients.required" },
        { Details(ingredients: new string('a', 501)), "dish.ingredients.too-long" },
        { Details(price: -1), "dish.price.range" },
        { Details(price: 100_001), "dish.price.range" },
        { Details(photo: "javascript:alert(1)"), "photo.invalid" }
    };

    [Theory]
    [MemberData(nameof(BadDishes), DisableDiscoveryEnumeration = true)]
    public void A_bad_dish_is_refused(DishDetails details, string code) =>
        Assert.Equal([code], Dish.Create(details).Errors.Select(e => e.Code));

    [Fact]
    public void A_dish_can_have_no_photo() => Assert.Equal("", Dish.Create(Details(photo: " ")).Value.Photo);

    public static TheoryData<LocalizedText, string?> CourseNames => new()
    {
        { new LocalizedText("Grills", "مشويات"), null },
        { new LocalizedText(new string('a', 60), new string('ك', 60)), null },
        { new LocalizedText(" ", "مشويات"), "course.name.required" },
        { new LocalizedText(new string('a', 61)), "course.name.too-long" },
        { new LocalizedText("Grills", new string('ك', 61)), "course.name.too-long" }
    };

    [Theory]
    [MemberData(nameof(CourseNames), DisableDiscoveryEnumeration = true)]
    public void Course_names_are_checked(LocalizedText name, string? code)
    {
        Assert.Equal(code is null ? [] : [code], Course.Create(name, 1).Errors.Select(e => e.Code));

        var course = Course.Create(new LocalizedText("Soups"), 1).Value;
        Assert.Equal(code is null, course.Rename(name).IsSuccess);
        Assert.Equal(code is null ? name.English : "Soups", course.Name.English);
    }

    [Theory]
    [InlineData("GRILLS", null, true)]
    [InlineData("Barbecue", "مشويات", true)]
    [InlineData("Barbecue", null, false)]
    [InlineData("Barbecue", "شوربة", false)]
    public void Names_are_the_same_when_either_language_matches(string english, string? arabic, bool same)
    {
        Assert.Equal(same, Course.Create(new LocalizedText("Grills", "مشويات"), 1).Value.HasSameName(new LocalizedText(english, arabic)));
        Assert.False(Course.Create(new LocalizedText("Soups"), 1).Value.HasSameName(new LocalizedText("Salads")));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(-3, false)]
    public void Ratings_go_from_one_to_five_stars(int stars, bool valid) =>
        Assert.Equal(valid ? [] : ["rating.range"], Rating.Create(1, Ids.Of(2), stars, null, DateTimeOffset.UnixEpoch).Errors.Select(e => e.Code));

    [Theory]
    [InlineData(null, null)]
    [InlineData(" \r\n ", null)]
    [InlineData("  Nice  ", "Nice")]
    [InlineData("One\r\nTwo", "One\nTwo")]
    [InlineData("One\n\nTwo", "One\n\nTwo")]
    [InlineData("One\n \n\t\n\n\nTwo", "One\n\nTwo")]
    public void Comments_are_cleaned(string? written, string? saved) => Assert.Equal(saved, Rating.Create(1, Ids.Of(2), 3, written, DateTimeOffset.UnixEpoch).Value.Comment);

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void Comments_have_a_limit(int length, bool valid)
    {
        // Spaces around it don't count, and neither does the second half of a new line.
        var comment = "a\r\n" + new string('x', length - 2) + "   ";
        Assert.Equal(valid ? [] : ["rating.comment.too-long"], Rating.Create(1, Ids.Of(2), 3, comment, DateTimeOffset.UnixEpoch).Errors.Select(e => e.Code));
    }

    [Theory]
    [InlineData("Salma", "Salma")]
    [InlineData("Salma Adel Hassan", "Salma")]
    [InlineData("  Salma\t Adel ", "Salma")]
    [InlineData("سلمى عادل", "سلمى")]
    [InlineData("عبد الرحمن أنور", "عبد الرحمن")]
    [InlineData("عبدالرحمن أنور", "عبدالرحمن")]
    [InlineData("أبو بكر حسن", "أبو بكر")]
    [InlineData("Abdulrahman Anwar", "Abdulrahman")]
    [InlineData("Abd Elrahman Anwar", "Abd Elrahman")]
    [InlineData("abd el rahman anwar", "abd el rahman")]
    [InlineData("Abu Bakr Hassan", "Abu Bakr")]
    [InlineData("Abd El", "Abd El")]
    [InlineData("عبد", "عبد")]
    [InlineData(" ", "")]
    public void The_first_name_is_found(string fullName, string expected) => Assert.Equal(expected, PersonName.First(fullName));

    [Fact]
    public void A_failed_update_changes_nothing()
    {
        var dish = Dish.Create(Details()).Value;

        Assert.True(dish.Update(Details(name: "New", price: -1)).IsFailure);
        Assert.Equal(("Koshari", 85), (dish.Name.English, dish.Price));
    }

    [Theory]
    [InlineData("https://example.com/a.jpg", true)]
    [InlineData("/img/a.jpg", true)]
    [InlineData("data:image/png;base64,AAAA", true)]
    [InlineData("", false)]
    [InlineData("//evil.com/a.jpg", false)]
    [InlineData("/\\evil.com/a.jpg", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hi", false)]
    [InlineData("img/a.jpg", false)]
    [InlineData("  /img/a.jpg  ", true)]
    // Browsers drop tabs and line breaks and read a backslash as a slash, so these would load from evil.com.
    [InlineData("/\t/evil.com/a.jpg", false)]
    [InlineData("/\n/evil.com/a.jpg", false)]
    [InlineData("/\r\n/evil.com/a.jpg", false)]
    [InlineData("/\t\\evil.com/a.jpg", false)]
    [InlineData("/img\\a.jpg", false)]
    [InlineData("/img/a b.jpg", false)]
    public void Photo_links_are_checked(string link, bool valid) => Assert.Equal(valid, PhotoLink.IsValid(link));

    [Theory]
    [InlineData("https://example.com/a.jpg", true)]
    [InlineData("HTTP://EXAMPLE.COM/a.jpg", true)]
    [InlineData(" https://example.com/a.jpg ", true)]
    [InlineData("/img/a.jpg", false)]
    [InlineData("data:image/png;base64,AAAA", false)]
    [InlineData("/\t/evil.com/a.jpg", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_web_addresses_are_photos_from_elsewhere(string? link, bool elsewhere) => Assert.Equal(elsewhere, PhotoLink.IsElsewhere(link));

    [Theory]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("01112345678", "+201112345678")]
    [InlineData("01212345678", "+201212345678")]
    [InlineData("01512345678", "+201512345678")]
    [InlineData("1012345678", "+201012345678")]
    [InlineData("+201012345678", "+201012345678")]
    [InlineData("201012345678", "+201012345678")]
    [InlineData("00201012345678", "+201012345678")]
    [InlineData("+20 (0) 10-1234-5678", "+201012345678")]
    [InlineData("  010 1234 5678 ", "+201012345678")]
    [InlineData("٠١٠١٢٣٤٥٦٧٨", "+201012345678")]
    [InlineData("۰۱۰۱۲۳۴۵۶۷۸", "+201012345678")]
    [InlineData("\u202A+20\u00A0101 234 5678\u202C", "+201012345678")]
    [InlineData("+966501234567", "+966501234567")]
    [InlineData("00966 50 123 4567", "+966501234567")]
    [InlineData("+1 (212) 555-0123", "+12125550123")]
    [InlineData("01312345678", null)]
    [InlineData("0101234567", null)]
    [InlineData("010123456789", null)]
    [InlineData("001012345678", null)]
    [InlineData("0223456789", null)]
    [InlineData("+20223456789", null)]
    [InlineData("966501234567", null)]
    [InlineData("+96650123", "+96650123")]
    [InlineData("+966501234567890", "+966501234567890")]
    [InlineData("+9665012", null)]
    [InlineData("+9665012345678901", null)]
    [InlineData("+1212555012", null)]
    [InlineData("+0123456789", null)]
    [InlineData("+", null)]
    [InlineData("++201012345678", null)]
    [InlineData("0101234567x", null)]
    [InlineData("<b>01012345678</b>", null)]
    [InlineData("my number", null)]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void Phone_numbers_are_kept_in_one_form(string? typed, string? kept)
    {
        Assert.Equal(kept, PhoneNumber.Normalize(typed));
        Assert.Equal(kept is not null, PhoneNumber.IsValid(typed));

        // What people see can be typed back in.
        if (kept is not null) Assert.Equal(kept, PhoneNumber.Normalize(PhoneNumber.Format(kept)));
    }

    [Theory]
    [InlineData("+201012345678", "+20 10 1234 5678")]
    [InlineData("+966501234567", "+966501234567")]
    public void Phone_numbers_are_easy_to_read(string kept, string shown) => Assert.Equal(shown, PhoneNumber.Format(kept));

    [Fact]
    public void Arabic_falls_back_to_English()
    {
        Assert.Equal("Koshari", new LocalizedText("Koshari", " ").In(Language.Arabic));
        Assert.Equal("كشري", new LocalizedText("Koshari", "كشري").In(Language.Arabic));
        Assert.Equal("Koshari", new LocalizedText("Koshari", "كشري").In(Language.English));
    }

    [Fact]
    public void A_failed_result_has_no_value()
    {
        Result<int> failed = DishErrors.NotFound;

        Assert.True(failed.Has(ErrorKind.NotFound));
        Assert.Throws<InvalidOperationException>(() => failed.Value);
        Assert.Throws<ArgumentException>(() => Result.Failure());
    }
}
