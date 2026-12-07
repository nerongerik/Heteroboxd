using Heteroboxd.Shared.Data;
using Heteroboxd.Shared.Models;
using Heteroboxd.Shared.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Heteroboxd.Wrapping.Background
{
    public class WrappingExecutor
    {
        public async Task Execute(IServiceProvider provider, int year, CancellationToken cancellationToken)
        {
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<HeteroboxdContext>();
            var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddYears(1);
            var users = await context.Users.AsNoTracking()
                .Select(user => new { user.Id, user.UserName })
                .ToListAsync(cancellationToken);

            // Sequential queries keep Railway's database connection use predictable.
            foreach (var user in users)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var watched = await (from record in context.UserWatchedFilms.AsNoTracking()
                                     join film in context.Films on record.FilmId equals film.Id
                                     where record.UserId == user.Id && record.Date >= start && record.Date < end
                                     select new { record.FilmId, record.Date, film.Length })
                    .ToListAsync(cancellationToken);
                var ratings = await context.Reviews.AsNoTracking()
                    .Where(review => review.AuthorId == user.Id && review.Date >= start && review.Date < end)
                    .Select(review => review.Rating)
                    .ToListAsync(cancellationToken);
                var filmIds = watched.Select(record => record.FilmId).Distinct().ToArray();
                var watchCounts = watched.GroupBy(record => record.FilmId)
                    .ToDictionary(group => group.Key, group => group.Count());
                var credits = filmIds.Length == 0
                    ? []
                    : await context.CelebrityCredits.AsNoTracking()
                        .Where(credit => filmIds.Contains(credit.FilmId) &&
                            (credit.Role == Role.Actor || credit.Role == Role.Director))
                        .Select(credit => new { credit.CelebrityId, credit.Role, credit.FilmId })
                        .ToListAsync(cancellationToken);

                var first = watched.OrderBy(record => record.Date).ThenBy(record => record.FilmId).FirstOrDefault();
                var last = watched.OrderByDescending(record => record.Date).ThenBy(record => record.FilmId).FirstOrDefault();
                var wrapping = await context.Wrappings.FindAsync([user.Id, year], cancellationToken)
                    ?? new Heteroboxd.Shared.Models.Wrapping { UserId = user.Id, Year = year };

                wrapping.UserName = user.UserName!;
                wrapping.FilmsWatched = watched.Count;
                wrapping.ReviewsRated = ratings.Count;
                wrapping.HoursWatched = watched.Sum(record => (int)Math.Ceiling(record.Length / 60.0));
                wrapping.AvgRating = ratings.Count == 0 ? 0 : ratings.Average();
                var favoriteActor = credits.Where(credit => credit.Role == Role.Actor)
                    .GroupBy(credit => credit.CelebrityId)
                    .Select(group => new { CelebrityId = group.Key, FilmsWatched = group.Sum(credit => watchCounts[credit.FilmId]) })
                    .OrderByDescending(group => group.FilmsWatched).ThenBy(group => group.CelebrityId)
                    .FirstOrDefault();
                var favoriteDirector = credits.Where(credit => credit.Role == Role.Director)
                    .GroupBy(credit => credit.CelebrityId)
                    .Select(group => new { CelebrityId = group.Key, FilmsWatched = group.Sum(credit => watchCounts[credit.FilmId]) })
                    .OrderByDescending(group => group.FilmsWatched).ThenBy(group => group.CelebrityId)
                    .FirstOrDefault();
                wrapping.FavActorId = favoriteActor?.CelebrityId;
                wrapping.FavActorFilmsWatched = favoriteActor?.FilmsWatched ?? 0;
                wrapping.FavDirectorId = favoriteDirector?.CelebrityId;
                wrapping.FavDirectorFilmsWatched = favoriteDirector?.FilmsWatched ?? 0;
                wrapping.FirstFilmId = first?.FilmId;
                wrapping.FirstFilmDate = first?.Date;
                wrapping.LastFilmId = last?.FilmId;
                wrapping.LastFilmDate = last?.Date;

                if (context.Entry(wrapping).State == EntityState.Detached) context.Wrappings.Add(wrapping);
                await context.SaveChangesAsync(cancellationToken);
                context.ChangeTracker.Clear();
            }
        }
    }
}
