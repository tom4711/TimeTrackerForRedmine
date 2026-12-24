namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Localization;

/// <summary>
/// The server did not answer in time. Kept apart from <see cref="OperationCanceledException"/>, which only means
/// that a newer request took over and must stay silent.
/// </summary>
public sealed class RedmineTimeoutException(Exception innerException) : Exception(null, innerException)
{
    public override string Message => UiText.Instance[TextKeys.ApiTimeout];
}
