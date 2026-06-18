using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(u => u.Id);
            e.Property(u => u.Id).UseSerialColumn();
            e.Property(u => u.GoogleSub).IsRequired();
            e.Property(u => u.Email).IsRequired();
            e.Property(u => u.DisplayName).IsRequired();
            e.Property(u => u.CreatedAt)
                .HasColumnType("timestamptz")
                .HasDefaultValueSql("now()");

            e.HasIndex(u => u.GoogleSub).IsUnique();
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Id).UseSerialColumn();
            e.Property(t => t.TokenHash).IsRequired();
            e.Property(t => t.IssuedAt)
                .HasColumnType("timestamptz")
                .HasDefaultValueSql("now()");
            e.Property(t => t.ExpiresAt)
                .HasColumnType("timestamptz");
            e.Property(t => t.RevokedAt)
                .HasColumnType("timestamptz");

            e.HasIndex(t => t.TokenHash).IsUnique();

            e.HasOne(t => t.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
