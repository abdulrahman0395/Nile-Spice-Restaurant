using NileSpice.Web.Models;

namespace NileSpice.UnitTests;

public class InboxTests
{
    [Theory]
    [InlineData("gmail.com", "https://mail.google.com/mail/")]
    [InlineData("googlemail.com", "https://mail.google.com/mail/")]
    [InlineData("outlook.com", "https://outlook.live.com/mail/")]
    [InlineData("hotmail.com", "https://outlook.live.com/mail/")]
    [InlineData("live.com", "https://outlook.live.com/mail/")]
    [InlineData("msn.com", "https://outlook.live.com/mail/")]
    [InlineData("yahoo.com", "https://mail.yahoo.com/")]
    [InlineData("ymail.com", "https://mail.yahoo.com/")]
    [InlineData("icloud.com", "https://www.icloud.com/mail/")]
    [InlineData("me.com", "https://www.icloud.com/mail/")]
    [InlineData("mac.com", "https://www.icloud.com/mail/")]
    [InlineData("proton.me", "https://mail.proton.me/")]
    [InlineData("protonmail.com", "https://mail.proton.me/")]
    [InlineData("pm.me", "https://mail.proton.me/")]
    public void Known_providers_open_their_inbox(string domain, string inbox) =>
        Assert.Equal(inbox, Inboxes.For($"sara@{domain}")?.Url);

    [Fact]
    public void Capitals_do_not_matter() => Assert.Equal("https://mail.google.com/mail/", Inboxes.For("Sara@GMAIL.com")?.Url);

    [Theory]
    [InlineData("sara@example.test")]
    [InlineData("sara@mail.gmail.com")]
    [InlineData("sara@gmail.co")]
    [InlineData("gmail.com")]
    public void Other_addresses_have_no_inbox(string email) => Assert.Null(Inboxes.For(email));
}
