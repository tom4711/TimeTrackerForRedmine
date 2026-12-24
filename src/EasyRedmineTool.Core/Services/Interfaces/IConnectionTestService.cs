namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models;

public interface IConnectionTestService
{
    Task<ConnectionTestResult> TestConnectionAsync(RedmineConnection connection, CancellationToken cancellationToken = default);
}
