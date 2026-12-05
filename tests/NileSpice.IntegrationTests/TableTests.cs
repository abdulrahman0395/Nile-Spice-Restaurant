using Microsoft.EntityFrameworkCore;
using NileSpice.Domain.Activities;
using NileSpice.Domain.Bookings;

namespace NileSpice.IntegrationTests;

[Collection("site")]
public class TableTests(Site site) : IAsyncLifetime
{
    private List<Place> _before = [];
    private long _historyBefore;

    public async Task InitializeAsync()
    {
        _before = await site.Db(db => db.Places.AsNoTracking().Where(p => p.RemovedAt == null).ToListAsync());
        _historyBefore = await site.Db(db => db.Activities.MaxAsync(a => (long?)a.Id)) ?? 0;
    }

    // The tests share one site, so each puts the floor back the way it was.
    public async Task DisposeAsync()
    {
        var ids = _before.Select(p => p.Id).ToList();
        await site.Db(db => db.Places.Where(p => !ids.Contains(p.Id)).ExecuteDeleteAsync());
        await site.Db(db => db.Places.ExecuteUpdateAsync(set => set.SetProperty(p => p.RemovedAt, DateTimeOffset.UtcNow)));
        foreach (var place in _before)
        {
            await site.Db(db => db.Places.Where(p => p.Id == place.Id).ExecuteUpdateAsync(set => set
                .SetProperty(p => p.Number, place.Number).SetProperty(p => p.Seats, place.Seats)
                .SetProperty(p => p.X, place.X).SetProperty(p => p.Y, place.Y).SetProperty(p => p.RemovedAt, (DateTimeOffset?)null)));
        }
    }

    [Fact]
    public async Task The_restaurant_starts_with_twelve_tables_and_two_family_rooms()
    {
        var admin = await site.OpenAsAdmin();
        var page = await admin.Get("/site/tables");

        Assert.Equal(
            [
                "Table 1, 2 seats", "Table 2, 2 seats", "Table 3, 2 seats", "Table 4, 2 seats", "Table 5, 2 seats",
                "Table 6, 3 seats", "Table 7, 3 seats", "Table 8, 3 seats", "Table 9, 3 seats",
                "Table 10, 5 seats", "Table 11, 5 seats", "Table 12, 5 seats",
                "Family room 1, 8 seats", "Family room 2, 12 seats"
            ], Spots(page));
        Assert.Contains("12 tables and 2 family rooms: 57 seats in all.", page.Text);
        Assert.Equal("Add a table or room", Panel(page));
        await TheFloorIsTidy();

        Assert.Contains("/site/tables", (await admin.Get("/site")).Html.QuerySelectorAll("main a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task An_admin_adds_tables_and_rooms_in_empty_spots()
    {
        var admin = await site.OpenAsAdmin();

        var table = await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Table"), ("Seats", "4"));
        var page = await admin.Get(table.Location!);
        Assert.Matches(@"^/site/tables\?place=\d+#change$", table.Location);
        Assert.Contains("Table 13 added.", page.Text);
        Assert.Equal("Table 13", Panel(page));
        Assert.Equal("Table 13, 4 seats", Spots(page)[12]);
        await TheFloorIsTidy();

        // The floor has no space left for a room, so it goes where it's in the way least, for the admin to move
        var room = await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Room"), ("Seats", "6"));
        page = await admin.Get(room.Location!);
        Assert.Contains("Family room 3 added. There was no empty space, so drag it where it goes.", page.Text);
        Assert.Equal("Family room 3, 6 seats", Spots(page)[^1]);
        Assert.Contains("13 tables and 3 family rooms: 67 seats in all.", (await admin.Get("/site/tables")).Text);
        await TheFloorIsInside();

        // Too many or too few seats
        Assert.Contains("A table has 2 to 10 seats", (await Follow(admin, await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Table"), ("Seats", "11")))).Text);
        Assert.Contains("A family room has 4 to 20 seats", (await Follow(admin, await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Room"), ("Seats", "3")))).Text);
        Assert.Equal(400, (await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Chair"), ("Seats", "4"))).Code);
        Assert.Equal(16, (await Places()).Count);

        Assert.Equal(["AddPlace ok Table 13", "AddPlace ok Family room 3"], await History(ActivityKind.AddPlace));
        Assert.Contains("Adding a table or room", (await admin.Get("/dashboard/activity?what=site")).Text);
    }

    [Fact]
    public async Task An_admin_changes_the_number_and_seats_of_a_table()
    {
        var admin = await site.OpenAsAdmin();
        var id = await IdOf(PlaceKind.Table, 1);

        var form = await admin.Get($"/site/tables?place={id}");
        Assert.Equal("Table 1", Panel(form));
        Assert.Equal("1", form.Html.QuerySelector("input[name=Number]")!.GetAttribute("value"));
        Assert.Equal(["2", "3", "4", "5", "6", "7", "8", "9", "10"], form.Html.QuerySelectorAll("select[name=Seats] option").Select(o => o.TextContent));
        Assert.Equal("2", form.Html.QuerySelector("select[name=Seats] option[selected]")!.TextContent);

        var saved = await admin.Send($"/site/tables?place={id}", $"/site/tables/{id}/edit", ("Number", "20"), ("Seats", "4"));
        Assert.Equal($"/site/tables?place={id}#change", saved.Location);
        var page = await admin.Get(saved.Location!);
        Assert.Contains("Table 20 saved.", page.Text);
        Assert.Contains("Table 20, 4 seats", Spots(page));

        Assert.Equal(["There is already a table with this number"], (await Edit(admin, id, "2", "4")).Errors);
        Assert.Equal(["Use a number from 1 to 99", "A table has 2 to 10 seats"], (await Edit(admin, id, "100", "11")).Errors);
        Assert.Equal(["Enter a number"], (await Edit(admin, id, "", "4")).Errors);
        Assert.Equal("Table 20", Panel(await Edit(admin, id, "", "4")));

        // A family room may share a number with a table, and has more seats to choose from
        var room = await IdOf(PlaceKind.Room, 1);
        Assert.Equal("4", (await admin.Get($"/site/tables?place={room}")).Html.QuerySelector("select[name=Seats] option")!.TextContent);
        Assert.Equal($"/site/tables?place={room}#change", (await Edit(admin, room, "20", "20")).Location);
        Assert.Equal(["There is already a family room with this number"], (await Edit(admin, await IdOf(PlaceKind.Room, 2), "20", "12")).Errors);

        // A table against the wall that grows is moved in
        await admin.SendFromScript("/site/tables", $"/site/tables/{id}/move", ("X", "0"), ("Y", "400"));
        Assert.Equal((86, 400), Where(await Place(id)));
        await Edit(admin, id, "20", "10");
        var grown = await Place(id);
        Assert.Equal((10, FloorPlan.Left + grown.Shape.HalfWidth), (grown.Seats, grown.X));
        await TheFloorIsInside();

        Assert.Equal(404, (await admin.Send("/site/tables", "/site/tables/999/edit", ("Number", "5"), ("Seats", "2"))).Code);
        Assert.Equal(["EditPlace ok Table 20", "EditPlace ok Family room 20", "EditPlace ok Table 20", "EditPlace ok Table 20"], await History(ActivityKind.EditPlace));
    }

    [Fact]
    public async Task An_admin_moves_tables_by_dragging_them_or_with_the_arrows()
    {
        var admin = await site.OpenAsAdmin();
        var id = await IdOf(PlaceKind.Table, 3);

        Assert.Equal("""{"x":500,"y":400}""", (await admin.SendFromScript("/site/tables", $"/site/tables/{id}/move", ("X", "500"), ("Y", "400"))).Text);
        Assert.Equal((500, 400), Where(await Place(id)));

        // The walls stop it
        Assert.Equal("""{"x":80,"y":644}""", (await admin.SendFromScript("/site/tables", $"/site/tables/{id}/move", ("X", "-300"), ("Y", "5000"))).Text);

        var moved = await admin.Press($"/site/tables?place={id}", "→Move Table 3 right");
        Assert.Equal($"/site/tables?place={id}#change", moved.Location);
        Assert.Equal((100, 644), Where(await Place(id)));
        await admin.Press($"/site/tables?place={id}", "↑Move Table 3 up");
        await admin.Press($"/site/tables?place={id}", "←Move Table 3 left");
        Assert.Equal((80, 624), Where(await Place(id)));
        await admin.Press($"/site/tables?place={id}", "↓Move Table 3 down");
        await admin.Press($"/site/tables?place={id}", "↓Move Table 3 down");
        Assert.Equal((80, 644), Where(await Place(id)));

        var spot = (await admin.Get("/site/tables")).Html.QuerySelector($"a.spot[data-move='/site/tables/{id}/move']")!;
        Assert.Equal(("translate(80 644)", "80", "644"), (spot.GetAttribute("transform"), spot.GetAttribute("data-x"), spot.GetAttribute("data-y")));

        Assert.Equal(400, (await admin.Send("/site/tables", $"/site/tables/{id}/move", ("Step", "sideways"))).Code);
        Assert.Equal(400, (await admin.Send("/site/tables", $"/site/tables/{id}/move", ("X", "10"))).Code);
        Assert.Equal(404, (await admin.Send("/site/tables", "/site/tables/999/move", ("Step", "up"))).Code);
        Assert.Equal(7, (await History(ActivityKind.EditPlace)).Count(e => e == "EditPlace ok Table 3"));
    }

    [Fact]
    public async Task A_removed_table_leaves_the_floor_and_frees_its_number()
    {
        var admin = await site.OpenAsAdmin();
        var id = await IdOf(PlaceKind.Table, 12);

        var removed = await admin.Press($"/site/tables?place={id}", "Remove");
        Assert.Equal("/site/tables", removed.Location);
        var page = await admin.Get("/site/tables");
        Assert.Contains("Table 12 removed.", page.Text);
        Assert.DoesNotContain("Table 12, 5 seats", Spots(page));
        Assert.Equal(13, Spots(page).Length);

        // It stays in the database for the bookings it had
        Assert.NotNull((await Place(id)).RemovedAt);
        Assert.Equal("Add a table or room", Panel(await admin.Get($"/site/tables?place={id}")));
        Assert.Equal(404, (await admin.Send("/site/tables", $"/site/tables/{id}/edit", ("Number", "30"), ("Seats", "2"))).Code);
        Assert.Equal(404, (await admin.Send("/site/tables", $"/site/tables/{id}/move", ("Step", "up"))).Code);
        Assert.Equal(404, (await admin.Send("/site/tables", $"/site/tables/{id}/remove")).Code);

        Assert.Contains("Table 12 added.", (await Follow(admin, await admin.Send("/site/tables", "/site/tables/add", ("Kind", "Table"), ("Seats", "5")))).Text);
        Assert.Equal(["DeletePlace ok Table 12"], await History(ActivityKind.DeletePlace));
    }

    private static string[] Spots(Page page) => [.. page.Html.QuerySelectorAll("svg a.spot").Select(a => a.GetAttribute("aria-label")!)];

    private static string Panel(Page page) => page.Html.QuerySelector("#panel-title")!.TextContent.Trim();

    private static (int, int) Where(Place place) => (place.X, place.Y);

    private static Task<Page> Edit(Browser admin, int id, string number, string seats) =>
        admin.Send($"/site/tables?place={id}", $"/site/tables/{id}/edit", ("Number", number), ("Seats", seats));

    private static async Task<Page> Follow(Browser browser, Page page) => await browser.Get(page.Location!);

    private Task<List<Place>> Places() => site.Db(db => db.Places.AsNoTracking().Where(p => p.RemovedAt == null).ToListAsync());

    private Task<Place> Place(int id) => site.Db(db => db.Places.AsNoTracking().SingleAsync(p => p.Id == id));

    private Task<int> IdOf(PlaceKind kind, int number) =>
        site.Db(db => db.Places.Where(p => p.RemovedAt == null && p.Kind == kind && p.Number == number).Select(p => p.Id).SingleAsync());

    /// <summary>What this test did that worked, as the history tells it.</summary>
    private Task<string[]> History(ActivityKind kind) => site.Db(async db =>
        (await db.Activities.AsNoTracking().Where(a => a.Id > _historyBefore && a.Kind == kind && a.Succeeded).OrderBy(a => a.Id).ToListAsync())
        .Select(a => $"{a.Kind} ok {a.Subject}").ToArray());

    private async Task TheFloorIsInside()
    {
        foreach (var place in await Places()) Assert.Equal(Where(place), FloorPlan.Keep(place.Shape, place.X, place.Y));
    }

    // Inside the walls, and nothing on top of anything else
    private async Task TheFloorIsTidy()
    {
        await TheFloorIsInside();
        var places = await Places();
        Assert.DoesNotContain(places, a => places.Exists(b => b.Id != a.Id && PlaceShape.Overlap(a.Shape, a.X, a.Y, b.Shape, b.X, b.Y)));
    }
}
