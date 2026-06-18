using Microsoft.EntityFrameworkCore;
using QuizMaker.Api.Models;

namespace QuizMaker.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<Concept> Concepts => Set<Concept>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<UserQuestion> UserQuestions => Set<UserQuestion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Register PostgreSQL native enums — must come before entity config.
        modelBuilder.HasPostgresEnum<QuestionKind>();
        modelBuilder.HasPostgresEnum<ReviewGrade>();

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

        modelBuilder.Entity<Source>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).UseSerialColumn();
            e.Property(s => s.Title).IsRequired();
            e.Property(s => s.Body).IsRequired();
            e.Property(s => s.Generation)
                .IsRequired()
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'{}'::jsonb");
            e.Property(s => s.CreatedAt)
                .HasColumnType("timestamptz")
                .HasDefaultValueSql("now()");

            e.HasOne(s => s.User)
                .WithMany(u => u.Sources)
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(s => s.UserId).HasDatabaseName("sources_user_id_idx");
        });

        modelBuilder.Entity<Concept>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).UseSerialColumn();
            e.Property(c => c.Label).IsRequired();
            e.Property(c => c.Summary).IsRequired();

            e.HasOne(c => c.Source)
                .WithMany(s => s.Concepts)
                .HasForeignKey(c => c.SourceId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(c => c.SourceId).HasDatabaseName("concepts_source_id_idx");
        });

        modelBuilder.Entity<Question>(e =>
        {
            e.HasKey(q => q.Id);
            e.Property(q => q.Id).UseSerialColumn();
            e.Property(q => q.Kind).HasColumnType("question_kind");
            e.Property(q => q.Prompt).IsRequired();
            e.Property(q => q.Body)
                .IsRequired()
                .HasColumnType("jsonb");
            e.Property(q => q.CreatedAt)
                .HasColumnType("timestamptz")
                .HasDefaultValueSql("now()");

            e.HasOne(q => q.Source)
                .WithMany(s => s.Questions)
                .HasForeignKey(q => q.SourceId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(q => q.Concept)
                .WithMany(c => c.Questions)
                .HasForeignKey(q => q.ConceptId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(q => q.SourceId).HasDatabaseName("questions_source_id_idx");
            e.HasIndex(q => q.ConceptId).HasDatabaseName("questions_concept_id_idx");
        });

        modelBuilder.Entity<UserQuestion>(e =>
        {
            e.HasKey(uq => new { uq.UserId, uq.QuestionId });
            e.Property(uq => uq.EaseFactor).HasDefaultValue(2.5f);
            e.Property(uq => uq.IntervalDays).HasDefaultValue(0);
            e.Property(uq => uq.Repetitions).HasDefaultValue(0);
            e.Property(uq => uq.Lapses).HasDefaultValue(0);
            e.Property(uq => uq.LastReviewedAt).HasColumnType("timestamptz");
            e.Property(uq => uq.NextReviewAt)
                .HasColumnType("timestamptz")
                .HasDefaultValueSql("now()");

            e.ToTable(t => t.HasCheckConstraint("ck_user_questions_ease_factor", "ease_factor >= 1.3"));

            e.HasOne(uq => uq.User)
                .WithMany(u => u.UserQuestions)
                .HasForeignKey(uq => uq.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(uq => uq.Question)
                .WithMany(q => q.UserQuestions)
                .HasForeignKey(uq => uq.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(uq => new { uq.UserId, uq.NextReviewAt })
                .HasDatabaseName("user_questions_due_idx");
        });
    }
}
