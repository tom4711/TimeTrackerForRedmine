namespace EasyRedmineTool.Tests;

using System.Text.Json;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Models.TimeEntries;

public sealed class TimeEntryPayloadTests
{
    [Fact]
    public void Payload_without_custom_fields_matches_the_redmine_shape()
    {
        var payload = EasyRedmineApiClient.CreateTimeEntryPayload(new TimeEntryRequest { IssueId = 42, Hours = 1.5, SpentOn = "2026-12-01", ActivityId = 9, Comments = "Review" });
        var json = JsonSerializer.Serialize(payload, RedmineJson.Context.TimeEntryPayload);
        Assert.Equal("{\"time_entry\":{\"issue_id\":42,\"hours\":1.5,\"spent_on\":\"2026-12-01\",\"activity_id\":9,\"comments\":\"Review\"}}", json);
    }

    [Fact]
    public void Payload_with_custom_fields_lists_id_and_value()
    {
        var payload = EasyRedmineApiClient.CreateTimeEntryPayload(new TimeEntryRequest
        {
            IssueId = 42,
            Hours = 2,
            SpentOn = "2026-12-01",
            ActivityId = 9,
            CustomFields = [new TimeEntryCustomFieldValue { Id = 3, Value = "remote" }]
        });
        var json = JsonSerializer.Serialize(payload, RedmineJson.Context.TimeEntryPayload);
        Assert.Equal("{\"time_entry\":{\"issue_id\":42,\"hours\":2,\"spent_on\":\"2026-12-01\",\"activity_id\":9,\"comments\":\"\",\"custom_fields\":[{\"id\":3,\"value\":\"remote\"}]}}", json);
    }
}
