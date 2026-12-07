namespace Heteroboxd.Shared.Models.DTO
{
    public class WrappingDto
    {
        public int Year { get; set; }
        public string Name { get; set; } = "";
        public int FilmsWatched { get; set; }
        public int ReviewsRated { get; set; }
        public int HoursWatched { get; set; }
        public double AvgRating { get; set; }
        public int? FavActorId { get; set; }
        public int FavActorFilmsWatched { get; set; }
        public string? ActorName { get; set; }
        public string? ActorHeadshotUrl { get; set; }
        public int? FavDirectorId { get; set; }
        public int FavDirectorFilmsWatched { get; set; }
        public string? DirectorName { get; set; }
        public string? DirectorHeadshotUrl { get; set; }
        public int? FirstFilmId { get; set; }
        public string? FirstFilmTitle { get; set; }
        public int? FirstFilmYear { get; set; }
        public DateTime? FirstFilmDate { get; set; }
        public string? FirstFilmPosterUrl { get; set; }
        public int? LastFilmId { get; set; }
        public string? LastFilmTitle { get; set; }
        public int? LastFilmYear { get; set; }
        public DateTime? LastFilmDate { get; set; }
        public string? LastFilmPosterUrl { get; set; }
    }
}
