using ServiceDesk.Data;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "ServiceDesk Ticket Processor";
});
builder.Services.AddServiceDeskData(builder.Configuration);
builder.Services.AddHostedService<ServiceDesk.Worker.TicketProcessorWorker>();

var host = builder.Build();
await DatabaseStartup.InitializeAsync(host.Services, host.Services.GetRequiredService<IConfiguration>());
await host.RunAsync();
