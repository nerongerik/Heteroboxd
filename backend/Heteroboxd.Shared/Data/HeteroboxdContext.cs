using Heteroboxd.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json;

namespace Heteroboxd.Shared.Data
{
    public class HeteroboxdContext : IdentityDbContext<User, IdentityRole<Guid>, Guid>
    {
        public HeteroboxdContext(DbContextOptions<HeteroboxdContext> options) : base(options) { }

        public DbSet<Film> Films { get; set; }
        public DbSet<Review> Reviews { get; set; }
        public DbSet<Comment> Comments { get; set; }
        public DbSet<Celebrity> Celebrities { get; set; }
        public DbSet<CelebrityCredit> CelebrityCredits { get; set; }
        public DbSet<ListEntry> ListEntries { get; set; }
        public DbSet<WatchlistEntry> WatchlistEntries { get; set; }
        public DbSet<UserList> UserLists { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<UserFavorites> UserFavorites { get; set; }
        public DbSet<UserWatchedFilm> UserWatchedFilms { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<Trending> Trendings { get; set; }
        public DbSet<Country> Countries { get; set; }
        public DbSet<UserLikedReview> UserLikedReviews { get; set; }
        public DbSet<UserLikedList> UserLikedLists { get; set; }
        public DbSet<UserRelationship> UserRelationships { get; set; }
        public DbSet<ImportJob> ImportJobs { get; set; }
        public DbSet<UserStannedCelebrity> UserStannedCelebrities { get; set; }
        public DbSet<PushToken> PushTokens { get; set; }
        public DbSet<Wrapping> Wrappings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder); //let Identity configure itself
            modelBuilder.HasPostgresExtension("pg_trgm");

            //map Identity tables to preferred names
            modelBuilder.Entity<User>(b =>
            {
                b.ToTable("Users");
                b.HasIndex(u => u.Email).IsUnique();
                b.HasIndex(u => u.UserName).IsUnique();
                b.HasIndex(u => u.Name)
                    .HasDatabaseName("IX_Users_Name_Trgm")
                    .HasMethod("gin")
                    .HasOperators("gin_trgm_ops");
                b.Property(u => u.Gender).HasConversion<string>();
            });

            modelBuilder.Entity<IdentityRole<Guid>>().ToTable("Roles");
            modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
            modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
            modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
            modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
            modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");

            //UserFavorites
            modelBuilder.Entity<UserFavorites>(entity =>
            {
                entity.HasKey(f => f.Id);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(uf => uf.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(uf => uf.Film1)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(uf => uf.Film2)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(uf => uf.Film3)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(uf => uf.Film4)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            //Film
            modelBuilder.Entity<Film>(entity =>
            {
                entity.HasKey(f => f.Id);

                entity.HasIndex(f => f.Slug).IsUnique();
                entity.HasIndex(f => f.WatchCount);
                entity.HasIndex(f => f.AverageRating);
                entity.HasIndex(f => f.Title)
                    .HasDatabaseName("IX_Films_Title_Trgm")
                    .HasMethod("gin")
                    .HasOperators("gin_trgm_ops");
                entity.HasIndex(f => f.OriginalTitle)
                    .HasDatabaseName("IX_Films_OriginalTitle_Trgm")
                    .HasMethod("gin")
                    .HasOperators("gin_trgm_ops");

                entity.Property(f => f.Collection)
                    .HasConversion(
                        v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null!),
                        v => JsonSerializer.Deserialize<Dictionary<int, string>>(v, (JsonSerializerOptions)null!)!
                    )
                    .HasColumnType("jsonb")
                    .Metadata.SetValueComparer(
                        new ValueComparer<Dictionary<int, string>>(
                            (d1, d2) => JsonSerializer.Serialize(d1, (JsonSerializerOptions)null!) ==
                                        JsonSerializer.Serialize(d2, (JsonSerializerOptions)null!),
                            d => d == null ? 0 : JsonSerializer.Serialize(d, (JsonSerializerOptions)null!).GetHashCode(),
                            d => d == null ? new Dictionary<int, string>()
                                : JsonSerializer.Deserialize<Dictionary<int, string>>(
                                        JsonSerializer.Serialize(d, (JsonSerializerOptions)null!),
                                        (JsonSerializerOptions)null!)!
                        )
                    );
            });

            //UserWatchedFilm
            modelBuilder.Entity<UserWatchedFilm>(entity =>
            {
                entity.HasKey(uwf => uwf.Id);
                entity.HasIndex(uwf => uwf.FilmId);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(uwf => uwf.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(uwf => uwf.FilmId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //Review
            modelBuilder.Entity<Review>(entity =>
            {
                entity.HasKey(r => r.Id);

                entity.HasIndex(r => new { r.AuthorId, r.FilmId }).IsUnique(); //one review per user per film
                entity.HasIndex(r => r.FilmId);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(r => r.AuthorId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(r => r.FilmId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //Comment
            modelBuilder.Entity<Comment>(entity =>
            {
                entity.HasKey(c => c.Id);

                entity.HasIndex(c => c.ReviewId);
                entity.HasIndex(c => c.AuthorId);

                entity.Property(c => c.Tombstone)
                      .HasConversion<string>();

                entity.HasOne<Review>()
                      .WithMany()
                      .HasForeignKey(c => c.ReviewId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(c => c.AuthorId)
                      .IsRequired(false)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            //Celebrity
            modelBuilder.Entity<Celebrity>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.HasIndex(c => c.Name)
                    .HasDatabaseName("IX_Celebrities_Name_Trgm")
                    .HasMethod("gin")
                    .HasOperators("gin_trgm_ops");
            });

            //CelebrityCredit
            modelBuilder.Entity<CelebrityCredit>(entity =>
            {
                entity.HasKey(cc => cc.Id);

                entity.HasOne<Celebrity>()
                      .WithMany()
                      .HasForeignKey(cc => cc.CelebrityId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(cc => cc.FilmId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //ListEntry
            modelBuilder.Entity<ListEntry>(entity =>
            {
                entity.HasKey(le => le.Id);
                entity.HasIndex(le => le.UserListId);

                entity.HasOne<UserList>()
                      .WithMany()
                      .HasForeignKey(le => le.UserListId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(le => le.FilmId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //WatchlistEntry
            modelBuilder.Entity<WatchlistEntry>(entity =>
            {
                entity.HasKey(wle => wle.Id);

                entity.HasIndex(wle => new { wle.UserId, wle.FilmId }).IsUnique(); //one entry per user per film

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(wle => wle.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Film>()
                      .WithMany()
                      .HasForeignKey(wle => wle.FilmId)
                      .OnDelete(DeleteBehavior.Cascade);
            });


            //UserList
            modelBuilder.Entity<UserList>(entity =>
            {
                entity.HasKey(ul => ul.Id);
                entity.HasIndex(ul => ul.Name)
                    .HasDatabaseName("IX_UserLists_Name_Trgm")
                    .HasMethod("gin")
                    .HasOperators("gin_trgm_ops");

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(ul => ul.AuthorId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //Notification
            modelBuilder.Entity<Notification>(entity =>
            {
                entity.HasKey(n => n.Id);

                entity.Property(n => n.ReferencedObject)
                      .HasConversion<string>();

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(n => n.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            //RefreshToken
            modelBuilder.Entity<RefreshToken>(entity =>
            {
                entity.HasKey(rt => rt.Id);
            });

            //Trending
            modelBuilder.Entity<Trending>(entity =>
            {
                entity.HasKey(t => t.FilmId);
            });

            //Country
            modelBuilder.Entity<Country>(entity =>
            {
                entity.HasKey(c => c.Code);
            });

            modelBuilder.Entity<UserLikedReview>(entity =>
            {
                entity.HasKey(ul => ul.Id);

                entity.HasIndex(ul => new { ul.UserId, ul.ReviewId }).IsUnique();
                entity.HasIndex(ul => ul.ReviewId);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(ul => ul.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Review>()
                      .WithMany()
                      .HasForeignKey(ul => ul.ReviewId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserLikedList>(entity =>
            {
                entity.HasKey(ul => ul.Id);

                entity.HasIndex(ul => new { ul.UserId, ul.ListId }).IsUnique();
                entity.HasIndex(ul => ul.ListId);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(ul => ul.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<UserList>()
                      .WithMany()
                      .HasForeignKey(ul => ul.ListId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserRelationship>(entity =>
            {
                entity.HasKey(ur => ur.Id);

                entity.HasIndex(ur => new { ur.UserId, ur.TargetId }).IsUnique();
                entity.HasIndex(ur => new { ur.TargetId, ur.NotificationsOn, ur.UserId })
                      .HasDatabaseName("IX_UserRelationships_NotifiableFollowers");

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(ur => ur.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(ur => ur.TargetId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ImportJob>(entity =>
            {
                entity.HasKey(ij => ij.Id);

                entity.HasIndex(ij => new { ij.UserId }).IsUnique();

                entity.Property(ij => ij.Status)
                      .HasConversion<string>();
            });

            modelBuilder.Entity<UserStannedCelebrity>(entity =>
            {
                entity.HasKey(usc => usc.Id);

                entity.HasIndex(usc => new { usc.UserId, usc.CelebrityId }).IsUnique();

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(usc => usc.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne<Celebrity>()
                      .WithMany()
                      .HasForeignKey(usc => usc.CelebrityId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PushToken>(entity =>
            {
                entity.HasKey(pt => pt.Id);

                entity.HasIndex(pt => pt.Token).IsUnique();
                entity.HasIndex(pt => pt.UserId);

                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(pt => pt.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Wrapping>(entity =>
            {
                entity.HasKey(w => new { w.UserId, w.Year });
                entity.HasIndex(w => new { w.UserName, w.Year }).IsUnique();
                entity.HasOne<User>().WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Celebrity>().WithMany().HasForeignKey(w => w.FavActorId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne<Celebrity>().WithMany().HasForeignKey(w => w.FavDirectorId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne<Film>().WithMany().HasForeignKey(w => w.FirstFilmId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne<Film>().WithMany().HasForeignKey(w => w.LastFilmId).OnDelete(DeleteBehavior.SetNull);
            });
        }
    }
}
