using Microsoft.EntityFrameworkCore;
using ServiceDesk.Domain;

namespace ServiceDesk.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<TicketComment> Comments => Set<TicketComment>();

    public DbSet<TicketEvent> Events => Set<TicketEvent>();

    public DbSet<NotificationLog> Notifications => Set<NotificationLog>();

    public DbSet<WorkerHeartbeat> Heartbeats => Set<WorkerHeartbeat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.Username).IsUnique();
            entity.HasIndex(user => user.Email).IsUnique();
            entity.Property(user => user.Username).HasMaxLength(64).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(128).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(128).IsRequired();
            entity.Property(user => user.Department).HasMaxLength(128).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(256).IsRequired();
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");
            entity.HasKey(ticket => ticket.Id);
            entity.HasIndex(ticket => ticket.Number).IsUnique();
            entity.HasIndex(ticket => ticket.Status);
            entity.HasIndex(ticket => ticket.DueAtUtc);
            entity.Property(ticket => ticket.Title).HasMaxLength(140).IsRequired();
            entity.Property(ticket => ticket.Description).HasMaxLength(4000).IsRequired();
            entity.HasOne(ticket => ticket.Requester)
                .WithMany(user => user.RequestedTickets)
                .HasForeignKey(ticket => ticket.RequesterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(ticket => ticket.Assignee)
                .WithMany(user => user.AssignedTickets)
                .HasForeignKey(ticket => ticket.AssigneeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TicketComment>(entity =>
        {
            entity.ToTable("TicketComments");
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.Body).HasMaxLength(2000).IsRequired();
            entity.HasOne(comment => comment.Ticket)
                .WithMany(ticket => ticket.Comments)
                .HasForeignKey(comment => comment.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(comment => comment.Author)
                .WithMany()
                .HasForeignKey(comment => comment.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TicketEvent>(entity =>
        {
            entity.ToTable("TicketEvents");
            entity.HasKey(history => history.Id);
            entity.Property(history => history.Action).HasMaxLength(64).IsRequired();
            entity.Property(history => history.OldValue).HasMaxLength(256);
            entity.Property(history => history.NewValue).HasMaxLength(256);
            entity.HasOne(history => history.Ticket)
                .WithMany(ticket => ticket.Events)
                .HasForeignKey(history => history.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(history => history.Actor)
                .WithMany()
                .HasForeignKey(history => history.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NotificationLog>(entity =>
        {
            entity.ToTable("NotificationLogs");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Channel).HasMaxLength(32).IsRequired();
            entity.Property(entry => entry.Message).HasMaxLength(1000).IsRequired();
            entity.HasIndex(entry => entry.CreatedAtUtc);
        });

        modelBuilder.Entity<WorkerHeartbeat>(entity =>
        {
            entity.ToTable("WorkerHeartbeats");
            entity.HasKey(beat => beat.Id);
            entity.HasIndex(beat => beat.WorkerName).IsUnique();
            entity.Property(beat => beat.WorkerName).HasMaxLength(64).IsRequired();
            entity.Property(beat => beat.Status).HasMaxLength(32).IsRequired();
            entity.Property(beat => beat.Detail).HasMaxLength(300);
        });
    }
}
