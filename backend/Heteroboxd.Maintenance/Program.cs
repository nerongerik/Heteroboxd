using Heteroboxd.Maintenance.Background;
using Heteroboxd.Shared.Data;
using Heteroboxd.Shared.Integrations;
using Heteroboxd.Shared.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var services = new ServiceCollection();

services.AddLogging(b => b.AddConsole());
services.AddSingleton<IConfiguration>(config);

services.AddDbContext<HeteroboxdContext>(options =>
    options.UseNpgsql(config.GetConnectionString("DefaultConnection"), o =>
        o.EnableRetryOnFailure(5, TimeSpan.FromSeconds(15), null)));

services.AddHttpClient<ITMDBClient, TMDBClient>(client =>
{
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {config["TMDB:AccessToken"]}");
});

services.AddHttpClient("Brevo", client =>
{
    client.BaseAddress = new Uri("https://api.brevo.com/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

services.AddScoped<ITMDBParser, TMDBParser>();
services.AddScoped<IR2Handler, R2Handler>();
services.AddScoped<IPushTokenRepository, PushTokenRepository>();

var PushInitialization = PushNotificationBootstrap.Configure(services, config);

var _provider = services.BuildServiceProvider();
var _logger = _provider.GetRequiredService<ILogger<MaintanenceExecutor>>();
var _executor = new MaintanenceExecutor();
var _cts = new CancellationTokenSource();
var _ct = _cts.Token;

if (PushInitialization.Status == PushNotificationInitializationStatus.Enabled)
    _logger.LogInformation("Firebase push delivery initialized and enabled");
else if (PushInitialization.Status == PushNotificationInitializationStatus.Disabled)
    _logger.LogInformation("Firebase push delivery is disabled; using no-op delivery");
else
    _logger.LogError(
        "Firebase push initialization failed; using no-op delivery. Verify Push:FirebaseCredentialsJson and Firebase permissions. Exception type {ExceptionType}",
        PushInitialization.ExceptionType);

_logger.LogInformation("=== Maintenance job started at {Time} UTC ===", DateTime.UtcNow);

try
{
    _logger.LogInformation("REMOVING INVALID REFRESH TOKENS...");
    await _executor.ExecuteRefreshPurge(_provider, _ct);

    _logger.LogInformation("REMOVING OLD NOTIFICATIONS...");
    await _executor.ExecuteNotificationPurge(_provider, _ct);

    _logger.LogInformation("REMOVING FINISHED IMPORTS FROM QUEUE...");
    await _executor.ExecuteImportJobPurge(_provider, _ct);

    _logger.LogInformation("REPAIRING FILM AGGREGATES...");
    await _executor.ExecuteFilmRepair(_provider, _ct);

    if (DateTime.UtcNow.Day == 1)
    {
        _logger.LogInformation("SYNCING COUNTRIES FROM TMDB...");
        await _executor.ExecuteCountrySync(_provider, _ct);
    }

    _logger.LogInformation("SYNCING TRENDING FILMS FROM TMDB...");
    await _executor.ExecuteTrendingSync(_provider, _ct);

    _logger.LogInformation("SYNCING CELEBRITY CHANGES FROM TMDB...");
    var tmdbSyncFailed = false;
    IReadOnlyList<int> skippedPersonPages = [];
    IReadOnlyList<int> skippedMoviePages = [];
    try
    {
        skippedPersonPages = await _executor.ExecuteCelebritySync(_provider, _ct);
    }
    catch (Exception ex)
    {
        tmdbSyncFailed = true;
        _logger.LogError(ex, "Celebrity changes sync failed; continuing with film changes sync");
    }

    _logger.LogInformation("SYNCING FILM CHANGES FROM TMDB...");
    try
    {
        skippedMoviePages = await _executor.ExecuteFilmSync(_provider, _ct);
    }
    catch (Exception ex)
    {
        tmdbSyncFailed = true;
        _logger.LogError(ex, "Film changes sync failed");
    }

    if (tmdbSyncFailed)
    {
        _logger.LogError("Maintenance failed because a TMDB sync could not complete");
        Environment.Exit(1);
    }

    if (skippedPersonPages.Count > 0 || skippedMoviePages.Count > 0)
        _logger.LogWarning(
            "Maintenance completed with skipped TMDB change pages. Person: {PersonPages}; movie: {MoviePages}",
            string.Join(", ", skippedPersonPages), string.Join(", ", skippedMoviePages));

    _logger.LogInformation("SENDING THE HEALTH CHECKPOINT EMAIL...");
    await _executor.ExecuteBrevoApiKeyRevival(_provider, _ct, skippedPersonPages, skippedMoviePages);

    _logger.LogInformation("=== Maintenance job finished at {Time} UTC ===", DateTime.UtcNow);
    Environment.Exit(0);
}
catch (Exception ex)
{
    _logger.LogError(ex, "Maintenance job failed");
    Environment.Exit(1);
}
