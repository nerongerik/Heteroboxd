using EFCore.BulkExtensions;
using Heteroboxd.Shared.Data;
using Heteroboxd.Shared.Integrations;
using Heteroboxd.Shared.Models;
using Heteroboxd.Shared.Models.DTO;
using Heteroboxd.Shared.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Heteroboxd.Maintenance.Background
{
    public interface IMaintanenceExecutor
    {
        Task ExecuteRefreshPurge(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteNotificationPurge(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteImportJobPurge(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteFilmRepair(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteCountrySync(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteTrendingSync(IServiceProvider _provider, CancellationToken CT);
        Task<IReadOnlyList<int>> ExecuteCelebritySync(IServiceProvider _provider, CancellationToken CT);
        Task<IReadOnlyList<int>> ExecuteFilmSync(IServiceProvider _provider, CancellationToken CT);
        Task ExecuteBrevoApiKeyRevival(IServiceProvider _provider, CancellationToken CT,
            IReadOnlyList<int> skippedPersonPages, IReadOnlyList<int> skippedMoviePages);
    }

    public class MaintanenceExecutor : IMaintanenceExecutor
    {
        private const int MaxTmdbChangePage = 1000;

        public async Task ExecuteRefreshPurge(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();

            await _context.RefreshTokens
                .Where(r => r.Used || r.Revoked || r.Expires < DateTime.UtcNow)
                .ExecuteDeleteAsync(CT);
        }

        public async Task ExecuteNotificationPurge(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();

            await _context.Notifications
                .Where(n => n.Date.AddDays(30) < DateTime.UtcNow)
                .ExecuteDeleteAsync(CT);
        }

        public async Task ExecuteImportJobPurge(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var _r2 = _scope.ServiceProvider.GetRequiredService<IR2Handler>();

            var Ids = await _context.ImportJobs
                .Where(ij => ij.Status == Shared.Models.Enums.ImportJobStatus.Completed || (ij.Status == Shared.Models.Enums.ImportJobStatus.Failed && ij.Date.AddDays(7) < DateTime.UtcNow))
                .Select(ij => ij.UserId)
                .ToListAsync(CT);

            foreach (var id in Ids)
            {
                await _r2.DeleteByUser(id, 1);
            }

            await _context.ImportJobs
                .Where(ij => ij.Status == Shared.Models.Enums.ImportJobStatus.Completed || (ij.Status == Shared.Models.Enums.ImportJobStatus.Failed && ij.Date.AddDays(7) < DateTime.UtcNow))
                .ExecuteDeleteAsync(CT);
        }

        public async Task ExecuteFilmRepair(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();

            await _context.Database.ExecuteSqlRawAsync(
                """
                WITH "WatchAggregates" AS (
                    SELECT
                        f."Id" AS "FilmId",
                        COALESCE(SUM(uwf."TimesWatched"), 0)::integer AS "WatchCount"
                    FROM "Films" AS f
                    LEFT JOIN "UserWatchedFilms" AS uwf ON uwf."FilmId" = f."Id"
                    GROUP BY f."Id"
                )
                UPDATE "Films" AS f
                SET "WatchCount" = aggregates."WatchCount"
                FROM "WatchAggregates" AS aggregates
                WHERE f."Id" = aggregates."FilmId"
                  AND f."WatchCount" IS DISTINCT FROM aggregates."WatchCount";
                """,
                CT
            );

            await _context.Database.ExecuteSqlRawAsync(
                """
                WITH "RatingAggregates" AS (
                    SELECT
                        f."Id" AS "FilmId",
                        COUNT(r."Id")::integer AS "RatingCount",
                        COALESCE(AVG(r."Rating"), 0.0)::double precision AS "AverageRating"
                    FROM "Films" AS f
                    LEFT JOIN "Reviews" AS r ON r."FilmId" = f."Id"
                    GROUP BY f."Id"
                )
                UPDATE "Films" AS f
                SET
                    "RatingCount" = aggregates."RatingCount",
                    "AverageRating" = aggregates."AverageRating"
                FROM "RatingAggregates" AS aggregates
                WHERE f."Id" = aggregates."FilmId"
                  AND (
                      f."RatingCount" IS DISTINCT FROM aggregates."RatingCount"
                      OR f."AverageRating" IS DISTINCT FROM aggregates."AverageRating"
                  );
                """,
                CT
            );
        }

        public async Task ExecuteCountrySync(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var _client = _scope.ServiceProvider.GetRequiredService<ITMDBClient>();

            var DontInclude = new HashSet<string>()
            {
                "XK", "AN", "BU", "CS", "SU", "TP", "XC", "XG", "XI", "YU", "ZR"
            };

            var Response = await _client.CountryConfigurationCall();
            var Countries = Response
                .Select(r => new Country(r.english_name!, r.iso_3166_1!))
                .Where(c => !DontInclude.Contains(c.Code));

            await _context.Countries.ExecuteDeleteAsync(CT);
            await _context.Countries.AddRangeAsync(Countries, CT);
            await _context.SaveChangesAsync(CT);
        }

        public async Task ExecuteTrendingSync(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var _client = _scope.ServiceProvider.GetRequiredService<ITMDBClient>();
            var _parser = _scope.ServiceProvider.GetRequiredService<ITMDBParser>();

            var Response = await _client.TrendingFilmsCall();
            var TrendingIds = Response?.results?
                .OrderByDescending(r => r.popularity)
                .Select(r => r.id)
                .Take(10)
                .ToList() ?? new();

            if (TrendingIds.Count == 0) return;

            var ExistingFilms = await _context.Films
                .Where(f => TrendingIds.Contains(f.Id))
                .ToListAsync(CT);

            var ExistingFilmIds = ExistingFilms.Select(f => f.Id).ToHashSet();
            var MissingIds = TrendingIds.Where(id => !ExistingFilmIds.Contains(id!.Value)).ToList();

            var FetchedDetails = new List<(int Id, TMDBInfoResponse Details)>();
            foreach (var id in MissingIds)
            {
                var Details = await _client.FilmDetailsCall(id!.Value);
                if (Details != null) FetchedDetails.Add((id!.Value, Details));
            }

            if (FetchedDetails.Count > 0)
            {
                var AllCelebIds = FetchedDetails
                    .SelectMany(fd => (fd.Details.credits?.cast?.Select(c => c.id!.Value) ?? []).Concat(fd.Details.credits?.crew?.Select(c => c.id!.Value) ?? []))
                    .Distinct();

                var ExistingCelebIds = await _context.Celebrities
                    .Where(c => AllCelebIds.Contains(c.Id))
                    .Select(c => c.Id)
                    .ToListAsync(CT);

                var ThreadsafeCelebs = new ConcurrentDictionary<int, byte>(ExistingCelebIds.Select(id => new KeyValuePair<int, byte>(id, 0)));

                foreach (var (id, details) in FetchedDetails)
                {
                    try
                    {
                        var (Film, Celebrities, Credits) = await _parser.ParseResponse(details, ThreadsafeCelebs);

                        await SaveNewFilmWithUniqueSlugAsync(_context, Film, CT);

                        if (Celebrities.Count != 0)
                            await _context.BulkInsertOrUpdateAsync(Celebrities, new BulkConfig
                            {
                                SetOutputIdentity = false,
                                UpdateByProperties = [nameof(Celebrity.Id)],
                                PropertiesToExcludeOnUpdate = [nameof(Celebrity.Name), nameof(Celebrity.Description), nameof(Celebrity.HeadshotUrl)]
                            });

                        if (Credits.Count != 0)
                            await _context.BulkInsertOrUpdateAsync(Credits, new BulkConfig
                            {
                                SetOutputIdentity = false,
                                UpdateByProperties = [nameof(CelebrityCredit.Id)]
                            });

                        if (Credits.Count != 0)
                            await NotifyFollowers(_provider, Film.Id, Film.Title, Credits, CT);

                        ExistingFilms.Add(Film);
                    }
                    catch { continue; }
                }
            }

            await _context.Trendings.ExecuteDeleteAsync(CT);

            int Rank = 1;
            foreach (var id in TrendingIds)
            {
                var Film = ExistingFilms.FirstOrDefault(f => f.Id == id);
                if (Film == null) continue;
                _context.Trendings.Add(new Trending(Film, Rank++));
            }

            await _context.SaveChangesAsync(CT);
        }

        public async Task<IReadOnlyList<int>> ExecuteCelebritySync(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var _client = _scope.ServiceProvider.GetRequiredService<ITMDBClient>();
            var _parser = _scope.ServiceProvider.GetRequiredService<ITMDBParser>();
            var logger = _scope.ServiceProvider.GetRequiredService<ILogger<MaintanenceExecutor>>();

            int Page = 1;
            int? TotalPages = null;
            var SkippedPages = new List<int>();
            var DeletedCelebs = new List<int>();
            var UpdatedCelebs = new List<int>();

            while (true)
            {
                TMDBChangesResponse Response;
                try
                {
                    Response = await _client.ChangesListCall("person", Page, CT);
                }
                catch (Newtonsoft.Json.JsonException ex) when (TotalPages.HasValue)
                {
                    logger.LogWarning(ex, "Skipping TMDB person changes page {Page} after retries", Page);
                    SkippedPages.Add(Page);
                    if (Page >= TotalPages || Page >= MaxTmdbChangePage) break;
                    Page++;
                    continue;
                }

                if (Response.results == null || Response.results.Count == 0) break;
                TotalPages = Response.total_pages;
                DeletedCelebs.AddRange(Response.results.Where(co => co.adult == null).Select(co => co.id));
                UpdatedCelebs.AddRange(Response.results.Where(co => co.adult == false).Select(co => co.id));
                if (Page >= Response.total_pages || Page >= MaxTmdbChangePage) break;
                Page++;
            }

            UpdatedCelebs = UpdatedCelebs.Distinct().ToList();

            await _context.Celebrities
                .Where(c => DeletedCelebs.Contains(c.Id))
                .ExecuteDeleteAsync(CT);

            var ParsedCelebrities = new ConcurrentBag<Celebrity>();

            await Parallel.ForEachAsync(UpdatedCelebs, new ParallelOptions { MaxDegreeOfParallelism = 20, CancellationToken = CT }, async (uc, _) =>
            {
                try
                {
                    TMDBCelebrityResponse? Details = null;
                    for (int Attempt = 1; Attempt <= 3; Attempt++)
                    {
                        try
                        {
                            Details = await _client.CelebrityDetailsCall(uc);
                            break;
                        }
                        catch
                        {
                            if (Attempt == 3) throw;
                            await Task.Delay(1000 * Attempt, CT);
                        }
                    }
                    if (Details == null) return;

                    var Celeb = _parser.ParseCelebrity(Details);
                    ParsedCelebrities.Add(Celeb);
                }
                catch { }
            });

            if (ParsedCelebrities.IsEmpty)
                return SkippedPages;

            var PCL = ParsedCelebrities.ToList();

            //flush in batches of 100
            for (int i = 0; i < PCL.Count; i += 100)
            {
                var Batch = PCL.Skip(i).Take(100);
                await _context.BulkInsertOrUpdateAsync(Batch, new BulkConfig
                {
                    SetOutputIdentity = false,
                    UpdateByProperties = [nameof(Celebrity.Id)]
                });
            }

            return SkippedPages;
        }

        public async Task<IReadOnlyList<int>> ExecuteFilmSync(IServiceProvider _provider, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var _client = _scope.ServiceProvider.GetRequiredService<ITMDBClient>();
            var _parser = _scope.ServiceProvider.GetRequiredService<ITMDBParser>();
            var logger = _scope.ServiceProvider.GetRequiredService<ILogger<MaintanenceExecutor>>();

            int Page = 1;
            int? TotalPages = null;
            var SkippedPages = new List<int>();
            var DeletedFilms = new List<int>();
            var UpdatedFilms = new List<int>();

            while (true)
            {
                TMDBChangesResponse Response;
                try
                {
                    Response = await _client.ChangesListCall("movie", Page, CT);
                }
                catch (Newtonsoft.Json.JsonException ex) when (TotalPages.HasValue)
                {
                    logger.LogWarning(ex, "Skipping TMDB movie changes page {Page} after retries", Page);
                    SkippedPages.Add(Page);
                    if (Page >= TotalPages || Page >= MaxTmdbChangePage) break;
                    Page++;
                    continue;
                }

                if (Response.results == null || Response.results.Count == 0) break;
                TotalPages = Response.total_pages;
                DeletedFilms.AddRange(Response.results.Where(co => co.adult == null).Select(co => co.id));
                UpdatedFilms.AddRange(Response.results.Where(co => co.adult == false).Select(co => co.id));
                if (Page >= Response.total_pages || Page >= MaxTmdbChangePage) break;
                Page++;
            }

            await _context.Films
                .Where(f => DeletedFilms.Contains(f.Id))
                .ExecuteDeleteAsync(CT);

            var FilmDetails = new ConcurrentBag<(int id, TMDBInfoResponse Details)>();
            await Parallel.ForEachAsync(UpdatedFilms, new ParallelOptions { MaxDegreeOfParallelism = 20, CancellationToken = CT }, async (uf, _) =>
            {
                var Details = await _client.FilmDetailsCall(uf);
                if (Details != null) FilmDetails.Add((uf, Details));
            });

            if (FilmDetails.IsEmpty)
                return SkippedPages;

            var FilmDetailsList = FilmDetails.ToList();

            var AllCelebIds = FilmDetailsList
                .SelectMany(fd => (fd.Details.credits?.cast?.Select(c => c.id!.Value) ?? []).Concat(fd.Details.credits?.crew?.Select(c => c.id!.Value) ?? []))
                .Distinct();

            var ExistingCelebIds = await _context.Celebrities
                .Where(c => AllCelebIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync(CT);

            var ThreadsafeCelebs = new ConcurrentDictionary<int, byte>(ExistingCelebIds.Select(id => new KeyValuePair<int, byte>(id, 0)));

            var ExistingFilms = await _context.Films
                .Where(f => UpdatedFilms.Contains(f.Id))
                .ToListAsync(CT);

            foreach (var (uf, details) in FilmDetailsList)
            {
                try
                {
                    var (Film, Celebrities, Credits) = await _parser.ParseResponse(details, ThreadsafeCelebs);

                    var Existing = ExistingFilms.FirstOrDefault(ef => ef.Id == uf);
                    bool NewFilm = Existing == null;

                    if (NewFilm)
                    {
                        await SaveNewFilmWithUniqueSlugAsync(_context, Film, CT);
                        ExistingFilms.Add(Film);
                    }
                    else
                    {
                        Existing!.UpdateFields(Film);

                        await _context.CelebrityCredits
                            .Where(cc => cc.FilmId == Existing.Id)
                            .ExecuteDeleteAsync(CT);

                        await _context.SaveChangesAsync(CT);
                    }

                    if (Celebrities.Count != 0)
                        await _context.BulkInsertOrUpdateAsync(Celebrities, new BulkConfig
                        {
                            SetOutputIdentity = false,
                            UpdateByProperties = [nameof(Celebrity.Id)],
                            PropertiesToExcludeOnUpdate = [nameof(Celebrity.Name), nameof(Celebrity.Description), nameof(Celebrity.HeadshotUrl)]
                        });

                    if (Credits.Count != 0)
                        await _context.BulkInsertOrUpdateAsync(Credits, new BulkConfig
                        {
                            SetOutputIdentity = false,
                            UpdateByProperties = [nameof(CelebrityCredit.Id)]
                        });

                    if (NewFilm && Credits.Count != 0)
                        await NotifyFollowers(_provider, Film.Id, Film.Title, Credits, CT);
                }
                catch { continue; }
            }

            return SkippedPages;
        }

        public async Task ExecuteBrevoApiKeyRevival(IServiceProvider _provider, CancellationToken CT,
            IReadOnlyList<int> skippedPersonPages, IReadOnlyList<int> skippedMoviePages)
        {
            using var _scope = _provider.CreateScope();
            var _config = _scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var _httpClientFactory = _scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
            var ApiKey = _config["Brevo:ApiKey"];
            var FromEmail = _config["Brevo:From"];

            if (string.IsNullOrWhiteSpace(ApiKey) || string.IsNullOrWhiteSpace(FromEmail))
                throw new InvalidOperationException("Brevo configuration is missing.");

            var hasSkippedPages = skippedPersonPages.Count > 0 || skippedMoviePages.Count > 0;
            var completedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'");
            var skippedEndpoints = new StringBuilder();
            if (skippedPersonPages.Count > 0)
                skippedEndpoints.Append($"<li>TMDB GET /3/person/changes: pages {string.Join(", ", skippedPersonPages)}</li>");
            if (skippedMoviePages.Count > 0)
                skippedEndpoints.Append($"<li>TMDB GET /3/movie/changes: pages {string.Join(", ", skippedMoviePages)}</li>");

            var Payload = new
            {
                sender = new { email = FromEmail, name = _config["Brevo:FromName"] ?? "Heteroboxd" },
                to = new[] { new { email = "nerongerik+daily@gmail.com" } },
                subject = hasSkippedPages ? "Heteroboxd Maintenance: TMDB pages skipped" : "Heteroboxd Maintenance",
                htmlContent = hasSkippedPages
                    ? $"<p>Heteroboxd maintenance completed at {completedAtUtc}, but these TMDB change-list pages were skipped after retries:</p><ul>{skippedEndpoints}</ul><p>Other pages were processed. The skipped pages still need to be synchronized.</p>"
                    : "<p>Heteroboxd maintenance completed successfully!</p>"
            };

            using var Request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            Request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            Request.Headers.Add("api-key", ApiKey);
            Request.Content = new StringContent(JsonSerializer.Serialize(Payload), Encoding.UTF8, "application/json");

            using var Response = await _httpClientFactory.CreateClient("Brevo").SendAsync(Request, CT);
            Response.EnsureSuccessStatusCode();
        }

        private async Task NotifyFollowers(IServiceProvider _provider, int FilmId, string Title, IEnumerable<CelebrityCredit> Credits, CancellationToken CT)
        {
            using var _scope = _provider.CreateScope();
            var _context = _scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();

            var CreditedCelebs = Credits.Select(c => c.CelebrityId).Distinct().ToList();
            if (CreditedCelebs.Count == 0) return;

            var Stans = await _context.UserStannedCelebrities
                .Where(usc => CreditedCelebs.Contains(usc.CelebrityId))
                .Select(usc => new { usc.UserId, usc.CelebrityId })
                .ToListAsync(CT);

            if (Stans.Count == 0) return;

            var CelebNames = await _context.Celebrities
                .Where(c => CreditedCelebs.Contains(c.Id))
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name, CT);

            var Notifications = Stans
                .Select(x =>
                {
                    return new Notification(
                        $"{TruncateName(CelebNames.GetValueOrDefault(x.CelebrityId, "Celebrity"))} has been credited in {TruncateTitle(Title)}.",
                        x.UserId,
                        ReferencedObject.Film,
                        FilmId.ToString()
                    );
                })
                .ToList();

            await _context.Notifications.AddRangeAsync(Notifications, CT);
            await _context.SaveChangesAsync(CT);

            try
            {
                var PushNotificationService = _scope.ServiceProvider.GetRequiredService<IPushNotificationService>();
                await PushNotificationService.SendAsync(Notifications, CT);
            }
            catch (Exception ex)
            {
                var Logger = _scope.ServiceProvider.GetRequiredService<ILogger<MaintanenceExecutor>>();
                Logger.LogError(
                    "Push delivery failed safely after celebrity-credit notification persistence; exception type {ExceptionType}, notification count {NotificationCount}",
                    ex.GetType().Name,
                    Notifications.Count);
            }
        }

        private async Task SaveNewFilmWithUniqueSlugAsync(HeteroboxdContext _context, Film Film, CancellationToken CT)
        {
            var BaseSlug = Film.Slug;

            for (int Attempt = 0; Attempt < 5; Attempt++)
            {
                Film.Slug = await ResolveUniqueFilmSlugAsync(_context, BaseSlug, CT);
                _context.Films.Add(Film);

                try
                {
                    await _context.SaveChangesAsync(CT);
                    return;
                }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == "23505")
                {
                    _context.Entry(Film).State = EntityState.Detached;
                }
                catch
                {
                    _context.Entry(Film).State = EntityState.Detached;
                    throw;
                }
            }

            throw new DbUpdateException($"Could not generate a unique slug for film {Film.Id}.");
        }

        private async Task<string> ResolveUniqueFilmSlugAsync(HeteroboxdContext _context, string BaseSlug, CancellationToken CT)
        {
            var Taken = await _context.Films
                .AsNoTracking()
                .Where(f => f.Slug == BaseSlug || EF.Functions.Like(f.Slug, BaseSlug + "-%"))
                .Select(f => f.Slug)
                .ToListAsync(CT);

            var TakenSet = Taken.ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (!TakenSet.Contains(BaseSlug)) return BaseSlug;

            for (int Suffix = 1; ; Suffix++)
            {
                var Candidate = $"{BaseSlug}-{Suffix}";
                if (!TakenSet.Contains(Candidate)) return Candidate;
            }
        }

        private string TruncateName(string Name, int MaxLength = 25) =>
            Name.Length <= MaxLength ? Name : $"{Name[..MaxLength]}...";

        private string TruncateTitle(string Title, int MaxLength = 50) =>
             Title.Length <= MaxLength ? $"\"{Title}\"" : $"\"{Title[..MaxLength]}...\"";
    }
}
