namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;

using System.Reflection;

public class RedmineConnectionTests
{
    [Fact]
    public void Text_form_does_not_reveal_the_key()
    {
        var connection = new RedmineConnection("https://redmine.example/", "top-secret");

        Assert.Equal("https://redmine.example/", connection.ToString());
        Assert.DoesNotContain("top-secret", $"{connection} {connection.Id}", StringComparison.Ordinal);
    }

    [Fact]
    public void Id_matches_the_identity_of_saved_connections()
    {
        var settings = new AppSettings { BaseUrl = " https://redmine.example ", ApiKey = "key" };

        Assert.Equal(ConnectionIdentity.Get("https://redmine.example", "key"), settings.GetConnection().Id);
        Assert.NotEqual(settings.GetConnection().Id, new RedmineConnection("https://redmine.example", "other").Id);
    }

    [Theory]
    [InlineData("https://redmine.example", "https://redmine.example/")]
    [InlineData("redmine.example/sub/", "https://redmine.example/sub/")]
    [InlineData("ftp://redmine.example", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Address_is_only_set_when_requests_can_use_it(string? typed, string? expected) =>
        Assert.Equal(expected, new RedmineConnection(typed, "key").Address?.AbsoluteUri);

    [Fact]
    public void Core_does_not_expose_http_responses()
    {
        var leaks = typeof(RedmineConnection).Assembly.GetExportedTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.ReturnType.ToString().Contains(nameof(HttpResponseMessage), StringComparison.Ordinal))
            .Select(method => $"{method.DeclaringType}.{method.Name}");

        Assert.Empty(leaks);
    }
}
