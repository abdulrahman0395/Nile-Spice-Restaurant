using NileSpice.Application.Abstractions;

namespace NileSpice.UnitTests;

public class EmailTests
{
    [Theory]
    [InlineData("sara@example.test", false)]
    [InlineData("sara@EXAMPLE.TEST", false)]
    [InlineData("sara@nilespice.test", false)]
    [InlineData("sara@gmail.com", true)]
    [InlineData("sara@test.com", true)]
    [InlineData("test@gmail.com", true)]
    public void Sample_addresses_on_the_test_domain_never_receive_mail(string address, bool canReceive) =>
        Assert.Equal(canReceive, EmailAddresses.CanReceive(address));
}
