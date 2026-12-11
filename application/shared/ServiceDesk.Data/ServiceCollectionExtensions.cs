using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ServiceDesk.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddServiceDeskData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options => ConfigureProvider(options, configuration));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<DirectoryService>();
        services.AddScoped<TicketService>();
        services.AddScoped<OverdueProcessor>();
        return services;
    }

    public static void ConfigureProvider(DbContextOptionsBuilder options, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? "Sqlite";
        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("SqlServer");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:SqlServer is required when Database:Provider is SqlServer.");
            }

            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(4), null);
                sql.CommandTimeout(30);
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
            return;
        }

        if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("Sqlite")
                ?? "Data Source=servicedesk.local.db";
            options.UseSqlite(connectionString, sqlite =>
            {
                sqlite.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sqlite.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
            return;
        }

        throw new InvalidOperationException($"Unsupported database provider '{provider}'.");
    }
}
