using Heteroboxd.Shared.Data;
using Heteroboxd.Shared.Models.DTO;
using Microsoft.EntityFrameworkCore;

namespace Heteroboxd.Shared.Repository
{
    public interface IWrappingRepository
    {
        Task<WrappingDto?> Get(string userName, int year, CancellationToken cancellationToken);
    }

    public class WrappingRepository(HeteroboxdContext context) : IWrappingRepository
    {
        public Task<WrappingDto?> Get(string userName, int year, CancellationToken cancellationToken) =>
            (from w in context.Wrappings.AsNoTracking()
             join user in context.Users on w.UserId equals user.Id
             join actorJoin in context.Celebrities on w.FavActorId equals actorJoin.Id into actors
             from actor in actors.DefaultIfEmpty()
             join directorJoin in context.Celebrities on w.FavDirectorId equals directorJoin.Id into directors
             from director in directors.DefaultIfEmpty()
             join firstJoin in context.Films on w.FirstFilmId equals firstJoin.Id into firstFilms
             from first in firstFilms.DefaultIfEmpty()
             join lastJoin in context.Films on w.LastFilmId equals lastJoin.Id into lastFilms
             from last in lastFilms.DefaultIfEmpty()
             where w.UserName == userName && w.Year == year
             select new WrappingDto
             {
                 Year = w.Year,
                 Name = user.Name,
                 FilmsWatched = w.FilmsWatched,
                 ReviewsRated = w.ReviewsRated,
                 HoursWatched = w.HoursWatched,
                 AvgRating = w.AvgRating,
                 FavActorId = w.FavActorId,
                 FavActorFilmsWatched = w.FavActorFilmsWatched,
                 ActorName = actor == null ? null : actor.Name,
                 ActorHeadshotUrl = actor == null ? null : actor.HeadshotUrl,
                 FavDirectorId = w.FavDirectorId,
                 FavDirectorFilmsWatched = w.FavDirectorFilmsWatched,
                 DirectorName = director == null ? null : director.Name,
                 DirectorHeadshotUrl = director == null ? null : director.HeadshotUrl,
                 FirstFilmId = w.FirstFilmId,
                 FirstFilmTitle = first == null ? null : first.Title,
                 FirstFilmYear = first == null ? null : first.Date.Year,
                 FirstFilmDate = w.FirstFilmDate,
                 FirstFilmPosterUrl = first == null ? null : first.PosterUrl,
                 LastFilmId = w.LastFilmId,
                 LastFilmTitle = last == null ? null : last.Title,
                 LastFilmYear = last == null ? null : last.Date.Year,
                 LastFilmDate = w.LastFilmDate,
                 LastFilmPosterUrl = last == null ? null : last.PosterUrl
             }).SingleOrDefaultAsync(cancellationToken);
    }
}
