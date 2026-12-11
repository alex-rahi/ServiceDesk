using System.Text.Json;
using ServiceDesk.Domain;

namespace ServiceDesk.Tests;

public class TicketWorkflowTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Pending, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Closed, false)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Pending, true)]
    [InlineData(TicketStatus.Pending, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Pending, TicketStatus.Open, false)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, false)]
    public void TransitionsMatchTheServiceDeskWorkflow(TicketStatus from, TicketStatus to, bool allowed)
    {
        Assert.Equal(allowed, TicketWorkflow.CanTransition(from, to));
    }

    [Fact]
    public void EmployeeCanCloseOwnResolvedTicketOnly()
    {
        Assert.True(TicketWorkflow.CanActorApply(UserRole.Employee, TicketStatus.Resolved, TicketStatus.Closed, isRequester: true));
        Assert.False(TicketWorkflow.CanActorApply(UserRole.Employee, TicketStatus.Resolved, TicketStatus.Closed, isRequester: false));
        Assert.False(TicketWorkflow.CanActorApply(UserRole.Employee, TicketStatus.Open, TicketStatus.Resolved, isRequester: true));
        Assert.True(TicketWorkflow.CanActorApply(UserRole.Agent, TicketStatus.Open, TicketStatus.InProgress, isRequester: false));
    }
}

public class UtcStampTests
{
    [Fact]
    public void UnspecifiedDatabaseTimesStayOnTheUtcClock()
    {
        var stored = new DateTime(2026, 12, 11, 16, 44, 0, DateTimeKind.Unspecified);
        Assert.Equal("2026-12-11 16:44 UTC", UtcStamp.Format(stored));
        Assert.Equal(DateTimeKind.Utc, UtcStamp.Normalize(stored).Kind);
    }

    [Fact]
    public void JsonRoundTripPreservesTheUtcInstant()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new UtcDateTimeJsonConverter());
        var stored = new DateTime(2026, 12, 11, 16, 44, 0, DateTimeKind.Unspecified);
        var json = JsonSerializer.Serialize(stored, options);
        var read = JsonSerializer.Deserialize<DateTime>(json, options);
        Assert.Contains("2026-12-11T16:44:00", json, StringComparison.Ordinal);
        Assert.Equal(stored, read);
        Assert.Equal(DateTimeKind.Utc, read.Kind);
    }
}

public class SlaTests
{
    [Theory]
    [InlineData(TicketPriority.Critical, 4)]
    [InlineData(TicketPriority.High, 8)]
    [InlineData(TicketPriority.Medium, 24)]
    [InlineData(TicketPriority.Low, 72)]
    public void ResponseTargetsFollowPriority(TicketPriority priority, int hours)
    {
        var created = new DateTime(2026, 12, 11, 15, 0, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.FromHours(hours), Sla.DueWithin(priority));
        Assert.Equal(created.AddHours(hours), Sla.DueAt(created, priority));
    }
}
