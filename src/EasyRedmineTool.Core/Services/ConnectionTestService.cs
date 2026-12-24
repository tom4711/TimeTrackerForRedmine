namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

public class ConnectionTestService(IEasyRedmineApiClient apiClient, ILogger<ConnectionTestService> logger) : IConnectionTestService
{
    private readonly IEasyRedmineApiClient _apiClient = apiClient;
    private readonly ILogger<ConnectionTestService> _logger = logger;

    public async Task<ConnectionTestResult> TestConnectionAsync(RedmineConnection connection, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connection.BaseUrl))
        {
            return Result(false, TextKeys.ConnectionBaseUrlMissing);
        }

        if (!connection.IsDemo && connection.Address is null)
        {
            return Result(false, TextKeys.ConnectionAddressInvalid);
        }

        if (string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            return Result(false, TextKeys.ConnectionApiKeyMissing);
        }

        try
        {
            await _apiClient.GetCurrentUserIdAsync(connection, cancellationToken);
            return Result(true, TextKeys.ConnectionSuccess);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RedmineApiException ex) when (ex.StatusCode is >= 400)
        {
            _logger.LogWarning(ex, "Connection test failed.");
            return Result(false, TextKeys.ConnectionFailed, ex.StatusCode, ex.StatusText.Render());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Connection test failed.");
            return Result(false, TextKeys.ConnectionError, ex.Message);
        }
    }

    private static ConnectionTestResult Result(bool success, string key, params object[] args) => new()
    {
        Success = success,
        Message = UiText.Instance.Get(key, args),
        MessageKey = key,
        MessageArgs = args
    };
}
