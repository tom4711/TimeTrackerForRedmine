namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;

public class ServerAddressTests
{
    [Theory]
    [InlineData("https://redmine.example/", "https://redmine.example/")]
    [InlineData("  https://redmine.example/redmine  ", "https://redmine.example/redmine")]
    [InlineData("HTTP://intranet:3000", "HTTP://intranet:3000")]
    [InlineData("redmine.example.com", "https://redmine.example.com")]
    [InlineData("redmine.example.com:8443/redmine", "https://redmine.example.com:8443/redmine")]
    [InlineData("https://[::1]:3000/", "https://[::1]:3000/")]
    [InlineData("demo", "demo")]
    [InlineData("https://demo.invalid", "https://demo.invalid")]
    public void Usable_addresses_are_kept_or_completed(string input, string expected)
    {
        Assert.True(ServerAddress.TryNormalize(input, out var address));
        Assert.Equal(expected, address);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("ftp://redmine.example")]
    [InlineData("file:///etc/hosts")]
    [InlineData("https://")]
    [InlineData("not an address")]
    [InlineData("https://redmine.example/issues?set_filter=1")]
    [InlineData("https://redmine.example/#top")]
    public void Unusable_addresses_are_refused(string? input) =>
        Assert.False(ServerAddress.TryNormalize(input, out _));

    [Theory]
    [InlineData(" HTTP://redmine.example", true)]
    [InlineData("https://redmine.example", false)]
    [InlineData("redmine.example", false)]
    [InlineData("", false)]
    public void Only_plain_http_is_insecure(string input, bool expected) =>
        Assert.Equal(expected, ServerAddress.IsInsecure(input));

    [Theory]
    [InlineData("https://redmine.example")]
    [InlineData("https://redmine.example/")]
    [InlineData("https://Redmine.example:443/redmine/")]
    [InlineData("http://redmine.example:3000")]
    public void Checking_an_address_keeps_the_identity_of_existing_settings(string stored)
    {
        Assert.True(ServerAddress.TryNormalize(stored, out var address));
        Assert.Equal(ConnectionIdentity.Get(stored, "key"), ConnectionIdentity.Get(address, "key"));
    }
}
