using ServiceDesk.Domain;

namespace ServiceDesk.Data;

public static class DemoIds
{
    public static readonly Guid JordanLee = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid CaseyNguyen = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SamPatel = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid AveryCole = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid RileyMorgan = Guid.Parse("55555555-5555-5555-5555-555555555555");
}

public static class DemoSeeder
{
    public static void Seed(AppDbContext database, string demoPassword)
    {
        if (database.Users.Any())
        {
            return;
        }

        var now = DateTime.UtcNow;
        var hash = PasswordHasher.Hash(demoPassword);
        var jordan = User(DemoIds.JordanLee, "jordan.lee", "Jordan Lee", "End-User Computing", UserRole.Employee, hash, now.AddMonths(-8));
        var casey = User(DemoIds.CaseyNguyen, "casey.nguyen", "Casey Nguyen", "Finance Systems", UserRole.Employee, hash, now.AddMonths(-6));
        var sam = User(DemoIds.SamPatel, "sam.patel", "Sam Patel", "Service Desk", UserRole.Agent, hash, now.AddYears(-2));
        var avery = User(DemoIds.AveryCole, "avery.cole", "Avery Cole", "Service Desk", UserRole.Agent, hash, now.AddYears(-1));
        var riley = User(DemoIds.RileyMorgan, "riley.morgan", "Riley Morgan", "IT Operations", UserRole.Administrator, hash, now.AddYears(-3));
        database.Users.AddRange(jordan, casey, sam, avery, riley);

        Ticket Make(
            int number,
            string title,
            string description,
            TicketPriority priority,
            TicketStatus status,
            TicketCategory category,
            UserAccount requester,
            UserAccount? assignee,
            DateTime created,
            DateTime? resolved,
            DateTime? closed)
        {
            var ticket = new Ticket
            {
                Id = Guid.NewGuid(),
                Number = number,
                Title = title,
                Description = description,
                Priority = priority,
                Status = status,
                Category = category,
                RequesterId = requester.Id,
                AssigneeId = assignee?.Id,
                CreatedAtUtc = created,
                UpdatedAtUtc = closed ?? resolved ?? created,
                DueAtUtc = Sla.DueAt(created, priority),
                ResolvedAtUtc = resolved,
                ClosedAtUtc = closed,
                OverdueNotified = false
            };
            ticket.Events.Add(Event(requester, "Created", null, $"{status} / {priority}", created));
            if (assignee is not null)
            {
                ticket.Events.Add(Event(sam, "Assigned", null, assignee.DisplayName, created.AddMinutes(20)));
            }

            return ticket;
        }

        var vpn = Make(
            1042,
            "VPN client fails after laptop refresh",
            "After the monthly laptop refresh, the VPN client closes during sign-in. The office network still works. This blocks access to the finance file share.",
            TicketPriority.High,
            TicketStatus.InProgress,
            TicketCategory.Network,
            jordan,
            sam,
            now.AddHours(-6),
            null,
            null);
        vpn.Comments.Add(Comment(sam, "Reproduced on the rebuilt image. Collecting the client log from the endpoint.", false, now.AddHours(-4)));

        var mailbox = Make(
            1048,
            "Shared mailbox missing for finance close",
            "The month-end shared mailbox is not listed in Outlook. Casey needs it before the Friday close. The mailbox was visible last week.",
            TicketPriority.Medium,
            TicketStatus.Open,
            TicketCategory.Email,
            casey,
            null,
            now.AddHours(-2),
            null,
            null);

        var badge = Make(
            1033,
            "Badge reader offline on floor 4",
            "The east badge reader on floor 4 shows a red light. Staff are using the west door. No other readers on that floor are affected.",
            TicketPriority.Low,
            TicketStatus.Pending,
            TicketCategory.Hardware,
            jordan,
            avery,
            now.AddDays(-2),
            null,
            null);
        badge.Comments.Add(Comment(avery, "Vendor dispatch is booked for the next business day. The west reader remains in service.", false, now.AddDays(-1)));
        badge.Comments.Add(Comment(avery, "Vendor ticket is V-4418. Do not share the vendor portal password in this ticket.", true, now.AddDays(-1).AddHours(1)));

        var payroll = Make(
            1051,
            "Payroll portal timing out for finance",
            "The payroll portal spins for more than a minute and then returns a gateway timeout. The problem started after 09:00 and affects the finance close team.",
            TicketPriority.Critical,
            TicketStatus.InProgress,
            TicketCategory.Software,
            casey,
            avery,
            now.AddHours(-6),
            null,
            null);
        payroll.Comments.Add(Comment(avery, "Application pool on the payroll host is running. Database calls from the portal are exceeding five seconds.", false, now.AddHours(-5)));

        var vendor = Make(
            1018,
            "Vendor portal access for a new buyer",
            "A new buyer in procurement needs an account on the vendor portal. The request was approved by the procurement manager in the attached process note.",
            TicketPriority.Low,
            TicketStatus.Resolved,
            TicketCategory.Access,
            jordan,
            sam,
            now.AddDays(-5),
            now.AddDays(-4),
            null);
        vendor.Comments.Add(Comment(sam, "Account created and the requester confirmed they can sign in.", false, now.AddDays(-4)));

        var printer = Make(
            1044,
            "Print queue stuck in the west wing",
            "Jobs sent to the west wing copier stay in the queue. Restarting the workstation did not clear them. Other floors are printing normally.",
            TicketPriority.Medium,
            TicketStatus.Open,
            TicketCategory.Hardware,
            jordan,
            null,
            now.AddHours(-30),
            null,
            null);

        var laptop = Make(
            1055,
            "New hire laptop for the design pod",
            "A design hire starts Monday and needs a standard laptop, dock, and the design software bundle. The desk is on floor 3, pod B.",
            TicketPriority.Medium,
            TicketStatus.Open,
            TicketCategory.Hardware,
            casey,
            null,
            now.AddHours(-3),
            null,
            null);

        var quarantine = Make(
            1039,
            "Mailbox quarantine false positive",
            "A supplier invoice was quarantined as spam. Finance needs the message released. The sender domain is on the approved supplier list.",
            TicketPriority.High,
            TicketStatus.Pending,
            TicketCategory.Email,
            casey,
            sam,
            now.AddDays(-1),
            null,
            null);
        quarantine.Comments.Add(Comment(sam, "Released the message and opened a filter review so the supplier domain is not quarantined again.", false, now.AddHours(-10)));

        var display = Make(
            1007,
            "Conference room display offline",
            "The display in conference room Hudson stays black. The cable was reseated and the source is set to HDMI. The room is booked for a customer meeting tomorrow.",
            TicketPriority.Low,
            TicketStatus.Closed,
            TicketCategory.Hardware,
            jordan,
            avery,
            now.AddDays(-12),
            now.AddDays(-11),
            now.AddDays(-10));
        display.Comments.Add(Comment(avery, "Replaced the HDMI cable. The display stays on after a reboot.", false, now.AddDays(-11)));

        var encryption = Make(
            1058,
            "Disk encryption policy not applying",
            "Two rebuilt laptops report that the disk encryption policy has not applied. Both are in the pilot device group and can otherwise sign in.",
            TicketPriority.High,
            TicketStatus.Open,
            TicketCategory.Software,
            casey,
            null,
            now.AddHours(-1),
            null,
            null);

        var sso = Make(
            1059,
            "SSO certificate expires this week",
            "The single sign-on certificate for the internal portal expires in five days. Users can still sign in. Operations asked for a tracked change before the expiry.",
            TicketPriority.Critical,
            TicketStatus.Open,
            TicketCategory.Access,
            jordan,
            null,
            now.AddHours(-5),
            null,
            null);

        var signature = Make(
            1022,
            "Email signature tool license count",
            "The email signature tool reports that no licenses are free. New hires cannot publish a signature. Existing users are unaffected.",
            TicketPriority.Medium,
            TicketStatus.Resolved,
            TicketCategory.Software,
            casey,
            sam,
            now.AddDays(-9),
            now.AddDays(-8),
            null);

        database.Tickets.AddRange(vpn, mailbox, badge, payroll, vendor, printer, laptop, quarantine, display, encryption, sso, signature);
        database.SaveChanges();
    }

    private static UserAccount User(
        Guid id,
        string username,
        string displayName,
        string department,
        UserRole role,
        string passwordHash,
        DateTime created) => new()
    {
        Id = id,
        Username = username,
        Email = $"{username}@helios.example",
        DisplayName = displayName,
        Department = department,
        Role = role,
        PasswordHash = passwordHash,
        IsActive = true,
        CreatedAtUtc = created
    };

    private static TicketEvent Event(UserAccount actor, string action, string? oldValue, string? newValue, DateTime created) => new()
    {
        Id = Guid.NewGuid(),
        ActorId = actor.Id,
        Action = action,
        OldValue = oldValue,
        NewValue = newValue,
        CreatedAtUtc = created
    };

    private static TicketComment Comment(UserAccount author, string body, bool isInternal, DateTime created) => new()
    {
        Id = Guid.NewGuid(),
        AuthorId = author.Id,
        Body = body,
        IsInternal = isInternal,
        CreatedAtUtc = created
    };
}
