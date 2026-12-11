using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ServiceDesk.Data;
using ServiceDesk.Domain;

namespace ServiceDesk.Tests;

public sealed class TestDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"servicedesk-{Guid.NewGuid():N}.db");

    public TestDatabase()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_path}").Options;
        Context = new AppDbContext(options);
        Context.Database.EnsureCreated();
        DemoSeeder.Seed(Context, "ServiceDesk!Demo1");
    }

    public AppDbContext Context { get; }

    public TicketService Tickets() => new(Context, TimeProvider.System, NullLogger<TicketService>.Instance);

    public DirectoryService Directory() => new(Context);

    public OverdueProcessor Processor() => new(Context, TimeProvider.System, NullLogger<OverdueProcessor>.Instance);

    public UserAccount User(string username) => Context.Users.Single(user => user.Username == username);

    public void Dispose()
    {
        Context.Dispose();
        TryDelete(_path);
        TryDelete(_path + "-wal");
        TryDelete(_path + "-shm");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}

public class PasswordHasherTests
{
    [Fact]
    public void RoundTripAcceptsTheOriginalPasswordOnly()
    {
        var hash = PasswordHasher.Hash("correct horse battery", iterations: 10_000);
        Assert.True(PasswordHasher.Verify("correct horse battery", hash));
        Assert.False(PasswordHasher.Verify("wrong horse battery", hash));
        Assert.False(PasswordHasher.Verify("correct horse battery", "not-a-hash"));
    }

    [Fact]
    public void VerifyRejectsExtremeIterationCounts()
    {
        Assert.False(PasswordHasher.Verify("password", "pbkdf2$10$c2FsdA==$aGFzaA=="));
    }
}

public class TicketServiceTests
{
    [Fact]
    public async Task CreateAssignsTheNextNumberAndResponseTarget()
    {
        using var database = new TestDatabase();
        var jordan = database.User("jordan.lee");
        var before = DateTime.UtcNow;
        var created = await database.Tickets().CreateAsync(new CreateTicketRequest
        {
            Title = "Dock does not drive two monitors",
            Description = "The dock on floor 3 only drives the left monitor after the laptop wakes.",
            Priority = "High",
            Category = "Hardware"
        }, jordan, CancellationToken.None);

        Assert.Equal("SD-1060", created.Number);
        Assert.Equal("Open", created.Status);
        Assert.Equal("Jordan Lee", created.Requester);
        Assert.InRange(created.DueAtUtc, before.AddHours(8).AddMinutes(-1), DateTime.UtcNow.AddHours(8).AddMinutes(1));
        Assert.Contains(created.History, item => item.Action == "Created");
    }

    [Fact]
    public async Task EmployeeCannotReadOrResolveSomeoneElsesTicket()
    {
        using var database = new TestDatabase();
        var jordan = database.User("jordan.lee");
        var casey = database.User("casey.nguyen");
        var created = await database.Tickets().CreateAsync(new CreateTicketRequest
        {
            Title = "Shared drive mapping disappeared",
            Description = "The finance share does not reconnect after the laptop locks.",
            Priority = "Medium",
            Category = "Access"
        }, jordan, CancellationToken.None);

        var forbidden = await Assert.ThrowsAsync<ServiceDeskException>(() =>
            database.Tickets().GetAsync(created.Id, casey, CancellationToken.None));
        Assert.Equal(403, forbidden.StatusCode);

        var resolve = await Assert.ThrowsAsync<ServiceDeskException>(() =>
            database.Tickets().ChangeStatusAsync(created.Id, new ChangeStatusRequest { Status = "Resolved" }, jordan, CancellationToken.None));
        Assert.Equal(403, resolve.StatusCode);
    }

    [Fact]
    public async Task AgentCanAssignAndRequesterCanCloseAfterResolution()
    {
        using var database = new TestDatabase();
        var jordan = database.User("jordan.lee");
        var sam = database.User("sam.patel");
        var created = await database.Tickets().CreateAsync(new CreateTicketRequest
        {
            Title = "Laptop needs the finance certificate",
            Description = "A rebuilt laptop cannot reach the finance portal until the certificate is installed.",
            Priority = "Medium",
            Category = "Access"
        }, jordan, CancellationToken.None);

        var assigned = await database.Tickets().AssignAsync(created.Id, new AssignTicketRequest { AssigneeId = sam.Id }, sam, CancellationToken.None);
        Assert.Equal("Sam Patel", assigned.Assignee);
        Assert.Equal("InProgress", assigned.Status);

        var resolved = await database.Tickets().ChangeStatusAsync(created.Id, new ChangeStatusRequest { Status = "Resolved", Note = "Certificate installed" }, sam, CancellationToken.None);
        var closed = await database.Tickets().ChangeStatusAsync(created.Id, new ChangeStatusRequest { Status = "Closed" }, jordan, CancellationToken.None);
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ClosedAtUtc);
        Assert.Contains(resolved.History, item => item.NewValue != null && item.NewValue.Contains("Certificate installed", StringComparison.Ordinal));

        var withNote = await database.Tickets().AddCommentAsync(created.Id, new AddCommentRequest
        {
            Body = "Internal follow-up is stored for the service desk only.",
            IsInternal = true
        }, sam, CancellationToken.None);
        Assert.Contains(withNote.Comments, comment => comment.IsInternal);
        var requesterView = await database.Tickets().GetAsync(created.Id, jordan, CancellationToken.None);
        Assert.DoesNotContain(requesterView.Comments, comment => comment.IsInternal);
    }

    [Fact]
    public async Task SearchTreatsQuotesAsTextAndHidesInternalNotesFromEmployees()
    {
        using var database = new TestDatabase();
        var casey = database.User("casey.nguyen");
        var sam = database.User("sam.patel");
        var badge = database.Context.Tickets.Single(ticket => ticket.Number == 1033);
        var visibleToAgent = await database.Tickets().GetAsync(badge.Id, sam, CancellationToken.None);
        var visibleToRequester = await database.Tickets().GetAsync(badge.Id, database.User("jordan.lee"), CancellationToken.None);
        Assert.Contains(visibleToAgent.Comments, comment => comment.IsInternal);
        Assert.DoesNotContain(visibleToRequester.Comments, comment => comment.IsInternal);

        var results = await database.Tickets().SearchAsync(
            new TicketQuery("O'Brien", null, null, null, false, false),
            casey,
            CancellationToken.None);
        Assert.NotNull(results);
    }

    [Fact]
    public async Task EmployeeDashboardCountsOnlyThatPersonsTickets()
    {
        using var database = new TestDatabase();
        var jordan = database.User("jordan.lee");
        var metrics = await database.Tickets().GetMetricsAsync(jordan, CancellationToken.None);
        var all = await database.Tickets().GetMetricsAsync(database.User("riley.morgan"), CancellationToken.None);
        Assert.Equal("mine", metrics.Scope);
        Assert.Equal("queue", all.Scope);
        Assert.True(metrics.Open + metrics.InProgress + metrics.Pending + metrics.Resolved + metrics.Closed <
                    all.Open + all.InProgress + all.Pending + all.Resolved + all.Closed);
        Assert.True(all.Overdue >= 1);
    }
}

public class OverdueProcessorTests
{
    [Fact]
    public async Task ProcessorLogsEachOverdueTicketOnceAndSkipsResolvedWork()
    {
        using var database = new TestDatabase();
        var first = await database.Processor().ProcessAsync(CancellationToken.None);
        var second = await database.Processor().ProcessAsync(CancellationToken.None);
        Assert.True(first >= 1);
        Assert.Equal(0, second);
        Assert.Equal(first, database.Context.Notifications.Count());
        Assert.DoesNotContain(database.Context.Notifications, entry => entry.Message.Contains("SD-1018", StringComparison.Ordinal));
        await database.Processor().RecordHeartbeatAsync(first, "Running", null, CancellationToken.None);
        var beat = database.Context.Heartbeats.Single();
        Assert.Equal(OverdueProcessor.WorkerName, beat.WorkerName);
        Assert.Equal("Running", beat.Status);
    }
}

public class DirectoryServiceTests
{
    [Fact]
    public async Task AuthenticationDoesNotRevealWhichFieldFailed()
    {
        using var database = new TestDatabase();
        var directory = database.Directory();
        var missing = await Assert.ThrowsAsync<ServiceDeskException>(() =>
            directory.AuthenticateAsync("nobody", "ServiceDesk!Demo1", CancellationToken.None));
        var wrong = await Assert.ThrowsAsync<ServiceDeskException>(() =>
            directory.AuthenticateAsync("jordan.lee", "not-the-password", CancellationToken.None));
        Assert.Equal(missing.Message, wrong.Message);

        var user = await directory.AuthenticateAsync("riley.morgan", "ServiceDesk!Demo1", CancellationToken.None);
        var created = await directory.CreateAsync(new CreateUserRequest
        {
            Username = "taylor.brooks",
            Email = "taylor.brooks@helios.example",
            DisplayName = "Taylor Brooks",
            Department = "Facilities",
            Role = "Employee",
            Password = "another-demo-password"
        }, user, CancellationToken.None);
        Assert.Equal("Employee", created.Role);
        Assert.Equal(409, (await Assert.ThrowsAsync<ServiceDeskException>(() => directory.CreateAsync(new CreateUserRequest
        {
            Username = "taylor.brooks",
            Email = "taylor.brooks2@helios.example",
            DisplayName = "Taylor Brooks",
            Department = "Facilities",
            Role = "Employee",
            Password = "another-demo-password"
        }, user, CancellationToken.None))).StatusCode);
    }
}
