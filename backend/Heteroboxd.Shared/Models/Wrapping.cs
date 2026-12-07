namespace Heteroboxd.Shared.Models
{
    public class Wrapping
    {
        public Guid UserId { get; set; }
        public int Year { get; set; }
        public string UserName { get; set; } = "";
        public int FilmsWatched { get; set; }
        public int ReviewsRated { get; set; }
        public int HoursWatched { get; set; }
        public double AvgRating { get; set; }
        public int? FavActorId { get; set; }
        public int FavActorFilmsWatched { get; set; }
        public int? FavDirectorId { get; set; }
        public int FavDirectorFilmsWatched { get; set; }
        public int? FirstFilmId { get; set; }
        public int? LastFilmId { get; set; }
        public DateTime? FirstFilmDate { get; set; }
        public DateTime? LastFilmDate { get; set; }
    }
}
