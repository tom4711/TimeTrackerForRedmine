namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;

public static class TestConnection
{
    public static RedmineConnection Redmine { get; } = new("https://redmine.example/", "secret");
}
