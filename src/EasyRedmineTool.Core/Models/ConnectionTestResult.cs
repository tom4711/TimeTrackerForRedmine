namespace EasyRedmineTool.Core.Models;

using EasyRedmineTool.Core.Localization;

public sealed record ConnectionTestResult(bool Success, LocalizedMessage Message);
