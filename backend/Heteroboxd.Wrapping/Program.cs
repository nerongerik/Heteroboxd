using Heteroboxd.Shared.Data;
using Heteroboxd.Wrapping.Background;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();
var connectionString = config.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Missing ConnectionStrings:DefaultConnection. Set it in appsettings.json or the ConnectionStrings__DefaultConnection environment variable.");

var services = new ServiceCollection();
services.AddLogging(builder => builder.AddConsole());
services.AddDbContext<HeteroboxdContext>(options =>
    options.UseNpgsql(connectionString, pg =>
        pg.EnableRetryOnFailure(5, TimeSpan.FromSeconds(15), null)));

using var provider = services.BuildServiceProvider();
using var cancellation = new CancellationTokenSource(TimeSpan.FromHours(3));
var logger = provider.GetRequiredService<ILogger<WrappingExecutor>>();

try
{
    logger.LogInformation("Wrapping job started at {Time} UTC", DateTime.UtcNow);
    await new WrappingExecutor().Execute(provider, DateTime.UtcNow.Year, cancellation.Token);
    logger.LogInformation("Wrapping job finished at {Time} UTC", DateTime.UtcNow);
}
catch (Exception exception)
{
    logger.LogError(exception, "Wrapping job failed");
    Environment.ExitCode = 1;
}
