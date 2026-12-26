using Heteroboxd.Shared.Models.DTO;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using HtmlAgilityPack;

namespace Heteroboxd.Shared.Integrations
{
    public sealed class RateLimiter
    {
        private readonly SemaphoreSlim _semaphore;
        private readonly TimeSpan _window;

        public RateLimiter(int maxPerWindow, TimeSpan window)
        {
            _semaphore = new SemaphoreSlim(maxPerWindow, maxPerWindow);
            _window = window;
        }

        public async Task ThrottleAsync()
        {
            await _semaphore.WaitAsync();
            _ = Task.Delay(_window).ContinueWith(_ => _semaphore.Release());
        }
    }
    public interface ITMDBClient
    {
        Task<TMDBInfoResponse?> FilmDetailsCall(int? TmdbId);
        Task<TMDBCollectionResponse> CollectionDetailsCall(int? TmdbId);
        Task<TMDBCelebrityResponse> CelebrityDetailsCall(int? TmdbId);
        Task<List<TMDBCountryResponse>> CountryConfigurationCall();
        Task<TMDBChangesResponse> ChangesListCall(string Path, int Page, CancellationToken cancellationToken = default);
        Task<TMDBTrendingResponse> TrendingFilmsCall();
    }
    public class TMDBClient : ITMDBClient
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private static readonly RateLimiter _rateLimiter = new(40, TimeSpan.FromSeconds(1));

        public TMDBClient(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
        }

        public async Task<TMDBInfoResponse?> FilmDetailsCall(int? TmdbId)
        {
            try
            {
                await _rateLimiter.ThrottleAsync();
                Console.WriteLine($"Calling the GET /details/ endpoint for Film of TmdbID: {TmdbId}");
                var Response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/movie/{TmdbId!}?append_to_response=credits");
                try
                {
                    Response.EnsureSuccessStatusCode();
                }
                catch
                {
                    return null;
                }

                var Json = await Response.Content.ReadAsStringAsync();
                var Result = JsonConvert.DeserializeObject<TMDBInfoResponse>(Json)!;

                if (Result == null || string.IsNullOrEmpty(Result.poster_path) || (Result.runtime < 40 && Result.vote_count < 500)) return null;
                if (Result.credits?.cast?.Any() != true || Result.credits?.crew?.Any() != true) return null;

                //scale kept cast according to popularity
                int Count = Math.Min(Result.credits.cast.Count, Result.vote_count > 5000 ? 50 : 25);
                Result.credits.cast = Result.credits.cast
                    .OrderBy(c => c.order)
                    .Take(Count)
                    .ToList();
                //filter and map crew members
                var FilteredCrew = new List<CrewMember>();
                foreach (var Crewer in Result.credits.crew)
                {
                    if (Crewer?.id == null) continue;
                    switch (Crewer.job?.ToLower())
                    {
                        case "director":
                        case "producer":
                        case "screenplay":
                        case "writer":
                        case "story":
                        case "original music composer":
                            FilteredCrew.Add(Crewer);
                            break;
                        default:
                            continue;
                    }
                }
                Result.credits.crew = FilteredCrew;

                return Result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error occurred: {ex}");
                return null;
            }
        }

        public async Task<TMDBCollectionResponse> CollectionDetailsCall(int? TmdbId)
        {
            try
            {
                await _rateLimiter.ThrottleAsync();
                Console.WriteLine($"Calling the GET /details/ endpoint for Collection of TmdbID: {TmdbId}");
                var Response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/collection/{TmdbId!}");
                Response.EnsureSuccessStatusCode();

                var Json = await Response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<TMDBCollectionResponse>(Json)!;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error occurred: {ex}");
                throw;
            }
        }

        public async Task<TMDBCelebrityResponse> CelebrityDetailsCall(int? TmdbId)
        {
            try
            {
                await _rateLimiter.ThrottleAsync();
                Console.WriteLine($"Calling the GET /details/ endpoint for Celebrity of TmdbID: {TmdbId}");
                var Response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/person/{TmdbId!}");
                Response.EnsureSuccessStatusCode();

                var Json = await Response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<TMDBCelebrityResponse>(Json)!;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error occurred: {ex}");
                throw;
            }
        }

        public async Task<List<TMDBCountryResponse>> CountryConfigurationCall()
        {
            try
            {
                await _rateLimiter.ThrottleAsync();
                Console.WriteLine($"Calling the GET /configuration/ endpoint for Countries");
                var Response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/configuration/countries?language=en-US");
                Response.EnsureSuccessStatusCode();

                var Json = await Response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<List<TMDBCountryResponse>>(Json)!;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error occurred: {ex}");
                throw;
            }
        }

        public async Task<TMDBChangesResponse> ChangesListCall(string Path, int Page, CancellationToken cancellationToken = default)
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await _rateLimiter.ThrottleAsync();
                    Console.WriteLine($"Calling the GET /changes/ endpoint for {Path} at Page: {Page}, attempt {attempt}");
                    using var response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/{Path}/changes?page={Page}", cancellationToken);
                    response.EnsureSuccessStatusCode();

                    var json = await response.Content.ReadAsStringAsync(cancellationToken);
                    try
                    {
                        return JsonConvert.DeserializeObject<TMDBChangesResponse>(json)
                            ?? throw new JsonSerializationException("TMDB returned an empty changes response.");
                    }
                    catch (JsonException)
                    {
                        Console.WriteLine($"Invalid TMDB {Path} changes page {Page}: {json.Length} characters, Content-Length {response.Content.Headers.ContentLength?.ToString() ?? "unknown"}.");
                        throw;
                    }
                }
                catch (Exception ex) when (attempt < 3 &&
                    (ex is JsonException || ex is HttpRequestException { StatusCode: null or System.Net.HttpStatusCode.TooManyRequests } ||
                     ex is HttpRequestException httpError && (int?)httpError.StatusCode >= 500 ||
                     ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    Console.WriteLine($"Retrying TMDB {Path} changes page {Page} after {ex.GetType().Name} (attempt {attempt}/3).");
                    await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
                }
            }

            throw new InvalidOperationException("TMDB changes request exhausted all attempts.");
        }

        public async Task<TMDBTrendingResponse> TrendingFilmsCall()
        {
            try
            {
                await _rateLimiter.ThrottleAsync();
                Console.WriteLine("Calling the GET /trending/ endpoint");
                var Response = await _httpClient.GetAsync($"{_configuration["TMDB:BaseUrl"]}/movie/popular");
                Response.EnsureSuccessStatusCode();

                var Json = await Response.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<TMDBTrendingResponse>(Json)!;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error occurred: {ex}");
                throw;
            }
        }
    }
}
