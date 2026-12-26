namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.Users;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

public class EasyRedmineApiClient(HttpClient httpClient, ILogger<EasyRedmineApiClient>? logger = null) : IEasyRedmineApiClient
{
    private const int PageLimit = 100;
    private const int MaxPaginationPages = 100;
    private const int MaxSingleIssueRequests = 20;
    private static readonly HttpRequestOptionsKey<string> ApiPathOption = new("RedmineApiPath");

    private readonly HttpClient _httpClient = httpClient;
    private readonly ILogger<EasyRedmineApiClient> _logger = logger ?? NullLogger<EasyRedmineApiClient>.Instance;

    public async Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default)
    {
        const string endpoint = "users/current.json";
        using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
        using var response = await SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, endpoint, cancellationToken);

        var result = await ReadAsync(response, RedmineJson.Context.UserResponse, endpoint, cancellationToken);
        return result?.User.Id;
    }

    public async Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default)
    {
        const string endpoint = "issue_statuses.json";
        using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
        using var response = await SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, endpoint, cancellationToken);

        var result = await ReadAsync(response, RedmineJson.Context.IssueStatusListResponse, endpoint, cancellationToken);
        return result?.IssueStatuses ?? [];
    }

    public async Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default)
    {
        return await GetAllPagesAsync<ProjectDto>("projects.json", project => project.Id, async offset =>
        {
            // set_filter replaces the server's default query, which may show only a part of the projects.
            var endpoint = $"projects.json?set_filter=1&status={ProjectDto.StatusActive}|{ProjectDto.StatusClosed}&limit={PageLimit}&offset={offset}";
            using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
            using var response = await SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, endpoint, cancellationToken);

            var page = await ReadAsync(response, RedmineJson.Context.ProjectListResponse, endpoint, cancellationToken);
            return (page?.Projects ?? [], page?.TotalCount ?? 0, page?.Offset ?? 0, page?.Limit ?? 0);
        });
    }

    public async Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
        RedmineConnection connection,
        int projectId,
        CancellationToken cancellationToken = default)
    {
        return await GetAllPagesAsync<IssueDto>("issues.json", issue => issue.Id, async offset =>
        {
            var query = BuildIssuesQuery(TicketAssigneeFilter.All, TicketStatusFilterKind.All, statusId: null, PageLimit, offset)
                + $"&project_id={projectId}&subproject_id=!*";
            var page = await GetIssuesPageAsync(connection, query, cancellationToken);
            return (page?.Issues ?? [], page?.TotalCount ?? 0, page?.Offset ?? 0, page?.Limit ?? 0);
        });
    }

    public async Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        RedmineConnection connection,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default)
    {
        return await GetAllPagesAsync<IssueDto>("issues.json", issue => issue.Id, async offset =>
        {
            var page = await GetIssuesPageAsync(
                connection, BuildIssuesQuery(assigneeFilter, statusKind, statusId, PageLimit, offset), cancellationToken);
            return (page?.Issues ?? [], page?.TotalCount ?? 0, page?.Offset ?? 0, page?.Limit ?? 0);
        });
    }

    private async Task<IssueListResponse?> GetIssuesPageAsync(
        RedmineConnection connection,
        string query,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, connection, query);
        using var response = await SendAsync(request, cancellationToken);

        await EnsureSuccessAsync(response, query, cancellationToken);
        return await ReadAsync(response, RedmineJson.Context.IssueListResponse, query, cancellationToken);
    }

    internal static string BuildIssuesQuery(
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId,
        int limit,
        int offset)
    {
        var parameters = new List<string>
        {
            $"limit={limit}",
            $"offset={offset}"
        };

        switch (assigneeFilter)
        {
            case TicketAssigneeFilter.Me:
                parameters.Add("assigned_to_id=me");
                break;
            case TicketAssigneeFilter.Unassigned:
                parameters.Add("assigned_to_id=!*");
                break;
        }

        parameters.Add(statusKind switch
        {
            TicketStatusFilterKind.Open => "status_id=open",
            TicketStatusFilterKind.Closed => "status_id=closed",
            TicketStatusFilterKind.Specific when statusId.HasValue => $"status_id={statusId.Value}",
            _ => "status_id=*"
        });

        return $"issues.json?{string.Join('&', parameters)}";
    }

    public Task<IssueResponse?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
        GetIssueAsync(connection, issueId, RedmineJson.Context.IssueResponse, cancellationToken);

    public async Task<IssueDetailsDto?> GetIssueDetailsAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
        (await GetIssueAsync(connection, issueId, RedmineJson.Context.IssueDetailsResponse, cancellationToken))?.Issue;

    /// <summary>Null when the ticket does not exist.</summary>
    private async Task<T?> GetIssueAsync<T>(
        RedmineConnection connection,
        int issueId,
        JsonTypeInfo<T> type,
        CancellationToken cancellationToken)
        where T : class
    {
        var endpoint = $"issues/{issueId}.json";
        using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
        using var response = await SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, endpoint, cancellationToken);

        return await ReadAsync(response, type, endpoint, cancellationToken);
    }

    public async Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        return await GetAllPagesAsync<TimeEntryDto>("time_entries.json", entry => entry.Id, async offset =>
        {
            var page = await GetMyTimeEntriesPageAsync(connection, from, to, PageLimit, offset, cancellationToken);
            return (page?.TimeEntries ?? [], page?.TotalCount ?? 0, page?.Offset ?? 0, page?.Limit ?? 0);
        });
    }

    public async Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default)
    {
        if (issueIds.Count == 0)
        {
            return [];
        }

        var issuesById = new Dictionary<int, IssueDto>();
        foreach (var batch in issueIds.Distinct().Chunk(PageLimit))
        {
            await LoadIssueBatchAsync(connection, batch, issuesById, cancellationToken);
        }

        await LoadMissingIssuesAsync(connection, issueIds, issuesById, cancellationToken);

        var unresolvedIds = issueIds.Where(id => !issuesById.ContainsKey(id)).ToList();
        if (unresolvedIds.Count > 0)
        {
            _logger.LogWarning("Issues could not be loaded: {IssueIds}", string.Join(", ", unresolvedIds));
        }

        return issueIds
            .Where(issuesById.ContainsKey)
            .Select(id => issuesById[id])
            .ToList();
    }

    private async Task LoadIssueBatchAsync(
        RedmineConnection connection,
        int[] batch,
        Dictionary<int, IssueDto> issuesById,
        CancellationToken cancellationToken)
    {
        var idsParam = string.Join(',', batch);
        var offset = 0;

        // The server may return fewer tickets per page than asked for, but never less than one.
        for (var page = 0; page < batch.Length; page++)
        {
            var endpoint = $"issues.json?issue_id={idsParam}&status_id=*&limit={PageLimit}&offset={offset}";
            using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
            using var response = await SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, endpoint, cancellationToken);

            var result = await ReadAsync(response, RedmineJson.Context.IssueListResponse, endpoint, cancellationToken);
            var issues = result?.Issues ?? [];
            foreach (var issue in issues)
            {
                issuesById[issue.Id] = issue;
            }

            offset += issues.Count;
            if (issues.Count == 0 || offset >= batch.Length || offset >= (result?.TotalCount ?? 0) || batch.All(issuesById.ContainsKey))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Asks for a few tickets one by one that the list left out. A ticket that became private must not hide the others,
    /// and a server in trouble must not get a request per ticket.
    /// </summary>
    private async Task LoadMissingIssuesAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        Dictionary<int, IssueDto> issuesById,
        CancellationToken cancellationToken)
    {
        foreach (var issueId in issueIds.Distinct().Where(id => !issuesById.ContainsKey(id)).Take(MaxSingleIssueRequests).ToList())
        {
            try
            {
                var response = await GetIssueByIdAsync(connection, issueId, cancellationToken);
                if (response?.Issue is { } issue)
                {
                    issuesById[issueId] = issue;
                }
            }
            catch (RedmineApiException ex) when (ex.StatusCode is (int)HttpStatusCode.Forbidden or (int)HttpStatusCode.NotFound)
            {
                // Not readable for this user; the caller learns about it from the shorter result.
            }
        }
    }

    private async Task<TimeEntriesListResponse?> GetMyTimeEntriesPageAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        int limit,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"time_entries.json?user_id=me&from={RedmineDates.FormatSpentOn(from)}&to={RedmineDates.FormatSpentOn(to)}&limit={limit}&offset={offset}&include=issue";
        using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
        using var response = await SendAsync(request, cancellationToken);

        await EnsureSuccessAsync(response, endpoint, cancellationToken);
        return await ReadAsync(response, RedmineJson.Context.TimeEntriesListResponse, endpoint, cancellationToken);
    }

    public async Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default)
    {
        var endpoints = new List<string>();

        if (projectId.HasValue)
        {
            endpoints.Add($"projects/{projectId.Value}.json?include=time_entry_activities");
            endpoints.Add($"projects/{projectId.Value}/time_entry_activities.json");
        }

        // Not documented for Redmine; kept for servers that only answer per ticket.
        if (issueId.HasValue)
        {
            endpoints.Add($"issues/{issueId.Value}.json?include=time_entry_activities");
            endpoints.Add($"issues/{issueId.Value}/time_entry_activities.json");
        }

        endpoints.Add("enumerations/time_entry_activities.json");

        RedmineApiException? lastFailure = null;
        var hadSuccessfulResponse = false;

        foreach (var endpoint in endpoints)
        {
            using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
            using var response = await SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                lastFailure = await CreateApiExceptionAsync(response, endpoint, cancellationToken);
                if (AffectsEveryEndpoint(response.StatusCode))
                {
                    throw lastFailure;
                }

                continue;
            }

            hadSuccessfulResponse = true;
            var parsed = ParseActivities(await response.Content.ReadAsStringAsync(cancellationToken), endpoint);
            if (parsed.Count > 0)
            {
                return parsed;
            }
        }

        if (!hadSuccessfulResponse && lastFailure is not null)
        {
            throw lastFailure;
        }

        return [];
    }

    public async Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default)
    {
        var endpoints = new List<string>();

        if (issueId.HasValue)
        {
            endpoints.Add($"time_entries.json?issue_id={issueId.Value}&user_id=me&limit=1");
        }

        if (projectId.HasValue)
        {
            endpoints.Add($"time_entries.json?project_id={projectId.Value}&user_id=me&limit=1");
        }

        endpoints.Add("time_entries.json?user_id=me&limit=1");

        RedmineApiException? lastFailure = null;
        var hadSuccessfulResponse = false;

        foreach (var endpoint in endpoints)
        {
            using var request = CreateRequest(HttpMethod.Get, connection, endpoint);
            using var response = await SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                lastFailure = await CreateApiExceptionAsync(response, endpoint, cancellationToken);
                if (AffectsEveryEndpoint(response.StatusCode))
                {
                    throw lastFailure;
                }

                continue;
            }

            hadSuccessfulResponse = true;
            var result = await ReadAsync(response, RedmineJson.Context.TimeEntriesListResponse, endpoint, cancellationToken);
            var entry = result?.TimeEntries?.FirstOrDefault();
            if (entry?.CustomFields is { Count: > 0 })
            {
                return entry.CustomFields;
            }
        }

        if (!hadSuccessfulResponse && lastFailure is not null)
        {
            throw lastFailure;
        }

        return [];
    }

    /// <summary>A wrong key, throttling or a server that is down: asking another address only adds load.</summary>
    private static bool AffectsEveryEndpoint(HttpStatusCode statusCode) => statusCode
        is HttpStatusCode.Unauthorized
        or HttpStatusCode.TooManyRequests
        or HttpStatusCode.BadGateway
        or HttpStatusCode.ServiceUnavailable
        or HttpStatusCode.GatewayTimeout;

    public async Task CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        const string endpoint = "time_entries.json";
        using var message = CreateRequest(HttpMethod.Post, connection, endpoint);
        message.Content = JsonContent.Create(CreateTimeEntryPayload(request), RedmineJson.Context.TimeEntryPayload);

        using var response = await SendAsync(message, cancellationToken);
        await EnsureSuccessAsync(response, endpoint, cancellationToken);

        // A login or proxy page also answers 200; only 201 says that the entry exists.
        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw CreateStatusException(response, endpoint, mayHaveBeenProcessed: true);
        }
    }

    public async Task UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"time_entries/{timeEntryId}.json";
        using var message = CreateRequest(HttpMethod.Put, connection, endpoint);
        message.Content = JsonContent.Create(CreateTimeEntryPayload(request), RedmineJson.Context.TimeEntryPayload);

        using var response = await SendAsync(message, cancellationToken);
        await EnsureSuccessAsync(response, endpoint, cancellationToken);
    }

    public async Task DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"time_entries/{timeEntryId}.json";
        using var message = CreateRequest(HttpMethod.Delete, connection, endpoint);

        using var response = await SendAsync(message, cancellationToken);
        await EnsureSuccessAsync(response, endpoint, cancellationToken);
    }

    internal static TimeEntryPayload CreateTimeEntryPayload(TimeEntryRequest request) => new()
    {
        TimeEntry = new TimeEntryPayloadBody
        {
            IssueId = request.IssueId,
            Hours = request.Hours,
            SpentOn = request.SpentOn,
            ActivityId = request.ActivityId,
            Comments = request.Comments,
            CustomFields = request.CustomFields.Count == 0
                ? null
                : request.CustomFields.Select(field => new TimeEntryPayloadCustomField { Id = field.Id, Value = field.Value }).ToArray()
        }
    };

    /// <summary>Sends every request. A timeout is an error, not a cancellation; a redirect is an error that names the address to configure instead.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw RedmineApiException.Timeout(request.RequestUri!.AbsolutePath, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw RedmineApiException.Unreachable(request.RequestUri!.AbsolutePath, ex);
        }

        if ((int)response.StatusCode is < 300 or > 399 || response.Headers.Location is not { } location)
        {
            return response;
        }

        using (response)
        {
            var requested = request.RequestUri!;
            _logger.LogWarning(
                "Redmine API request was redirected: {Endpoint} {StatusCode}",
                requested.AbsolutePath,
                (int)response.StatusCode);
            throw new RedmineApiException(requested.AbsolutePath)
            {
                StatusCode = (int)response.StatusCode,
                StatusText = LocalizedMessage.Literal(response.ReasonPhrase),
                Detail = LocalizedMessage.FromKey(TextKeys.ApiRedirected, GetRedirectBaseAddress(request, new Uri(requested, location)))
            };
        }
    }

    /// <summary>The redirect target without the API path, which is what belongs in the settings.</summary>
    private static string GetRedirectBaseAddress(HttpRequestMessage request, Uri target)
    {
        var address = target.GetLeftPart(UriPartial.Path);
        return request.Options.TryGetValue(ApiPathOption, out var apiPath)
            && address.EndsWith("/" + apiPath, StringComparison.OrdinalIgnoreCase)
                ? address[..^apiPath.Length]
                : address;
    }

    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string endpoint,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw await CreateApiExceptionAsync(response, endpoint, cancellationToken);
    }

    private async Task<RedmineApiException> CreateApiExceptionAsync(
        HttpResponseMessage response,
        string endpoint,
        CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogWarning(
            "Redmine API request failed: {Endpoint} {StatusCode} {ReasonPhrase}",
            endpoint,
            (int)response.StatusCode,
            response.ReasonPhrase);

        return CreateStatusException(
            response,
            endpoint,
            mayHaveBeenProcessed: response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout,
            RedmineErrorBody.Parse(body));
    }

    private static RedmineApiException CreateStatusException(
        HttpResponseMessage response,
        string endpoint,
        bool mayHaveBeenProcessed,
        IReadOnlyList<LocalizedMessage>? errors = null) => new(endpoint)
    {
        StatusCode = (int)response.StatusCode,
        StatusText = LocalizedMessage.Literal(response.ReasonPhrase),
        Errors = errors ?? [],
        MayHaveBeenProcessed = mayHaveBeenProcessed
    };

    private static async Task<T?> ReadAsync<T>(
        HttpResponseMessage response,
        JsonTypeInfo<T> type,
        string endpoint,
        CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(type, cancellationToken);
        }
        catch (JsonException ex)
        {
            throw InvalidResponse(endpoint, ex);
        }
    }

    private static JsonDocument ParseJson(string json, string endpoint)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw InvalidResponse(endpoint, ex);
        }
    }

    /// <summary>Usually a login or proxy page that answers instead of Redmine.</summary>
    private static RedmineApiException InvalidResponse(string endpoint, JsonException innerException) => new(endpoint, innerException)
    {
        Detail = LocalizedMessage.FromKey(TextKeys.ApiInvalidResponse)
    };

    private static HttpRequestMessage CreateRequest(HttpMethod method, RedmineConnection connection, string relativeOrAbsolutePath)
    {
        if (connection.Address is not { } address)
        {
            throw new RedmineApiException(relativeOrAbsolutePath)
            {
                Detail = LocalizedMessage.FromKey(TextKeys.ConnectionAddressInvalid)
            };
        }

        var targetUri = new Uri(address, relativeOrAbsolutePath);

        var request = new HttpRequestMessage(method, targetUri);
        request.Options.Set(ApiPathOption, relativeOrAbsolutePath.Split('?')[0]);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("X-Redmine-API-Key", connection.ApiKey);

        return request;
    }

    private static List<TimeEntryActivityDto> ParseActivities(string json, string endpoint)
    {
        using var doc = ParseJson(json, endpoint);
        var root = doc.RootElement;

        if (TryReadActivitiesArray(root, out var directActivities))
        {
            return directActivities;
        }

        if (root.TryGetProperty("issue", out var issue) && TryReadActivitiesArray(issue, out var issueActivities))
        {
            return issueActivities;
        }

        if (root.TryGetProperty("project", out var project) && TryReadActivitiesArray(project, out var projectActivities))
        {
            return projectActivities;
        }

        return [];
    }

    private static bool TryReadActivitiesArray(JsonElement source, out List<TimeEntryActivityDto> activities)
    {
        activities = [];

        if (!TryGetArray(source, "time_entry_activities", out var array)
            && !TryGetArray(source, "activities", out array)
            && !TryGetArray(source, "allowed_activities", out array))
        {
            return false;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (!item.TryGetProperty("id", out var idProperty)
                || idProperty.ValueKind != JsonValueKind.Number
                || !idProperty.TryGetInt32(out var id))
            {
                continue;
            }

            var name = item.TryGetProperty("name", out var nameProperty)
                ? nameProperty.GetString() ?? string.Empty
                : string.Empty;

            activities.Add(new TimeEntryActivityDto
            {
                Id = id,
                Name = name
            });
        }

        return true;
    }

    private static bool TryGetArray(JsonElement source, string propertyName, out JsonElement value) 
        => source.TryGetProperty(propertyName, out value) && value.ValueKind == JsonValueKind.Array;

    private static async Task<IReadOnlyList<T>> GetAllPagesAsync<T>(
        string endpoint,
        Func<T, int> getId,
        Func<int, Task<(IReadOnlyList<T> Items, int Total, int Offset, int Limit)>> loadPage)
    {
        var all = new List<T>();
        var seenIds = new HashSet<int>();
        var offset = 0;
        int? total = null;
        for (var pageIndex = 0; pageIndex < MaxPaginationPages; pageIndex++)
        {
            var page = await loadPage(offset);
            if (page.Total > 0)
            {
                total = page.Total;
            }

            // Zero also represents omitted metadata in the response models.
            if (page.Offset > 0 && page.Offset != offset)
            {
                throw IncompletePagination(endpoint, TextKeys.ApiPaginationUnexpectedOffset);
            }

            if (page.Items.Count == 0)
            {
                if (total.HasValue && all.Count < total.Value)
                {
                    throw IncompletePagination(endpoint, TextKeys.ApiPaginationNoMoreRecords);
                }

                return all;
            }

            foreach (var item in page.Items)
            {
                if (!seenIds.Add(getId(item)))
                {
                    throw IncompletePagination(endpoint, TextKeys.ApiPaginationRepeatedRecords);
                }
            }

            all.AddRange(page.Items);
            if (total.HasValue ? all.Count >= total.Value : page.Items.Count < (page.Limit > 0 ? page.Limit : PageLimit))
            {
                return all;
            }

            // Advance by records actually consumed, including server-reduced pages.
            offset = checked(offset + page.Items.Count);
        }

        throw IncompletePagination(endpoint, TextKeys.ApiPaginationSafetyLimit, MaxPaginationPages);
    }

    private static RedmineApiException IncompletePagination(string endpoint, string detailKey, params object[] detailArgs) =>
        new(endpoint)
        {
            StatusCode = (int)HttpStatusCode.OK,
            StatusText = LocalizedMessage.FromKey(TextKeys.ApiFetchIncomplete),
            Detail = LocalizedMessage.FromKey(detailKey, detailArgs)
        };
}
