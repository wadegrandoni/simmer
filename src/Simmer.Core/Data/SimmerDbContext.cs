using Microsoft.EntityFrameworkCore;
using Simmer.Core.Data.Entities;

namespace Simmer.Core.Data;

public class SimmerDbContext : DbContext
{
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
    public DbSet<SimulationEvent> SimulationEvents => Set<SimulationEvent>();
    public DbSet<EvaluationResult> EvaluationResults => Set<EvaluationResult>();
    public DbSet<Setting> Settings => Set<Setting>();

    public SimmerDbContext(DbContextOptions<SimmerDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TrainingSession>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RaceName).IsRequired();
            entity.Property(e => e.RaceType).IsRequired();
            entity.Property(e => e.Gender).IsRequired();
            entity.Property(e => e.Status).IsRequired();

            entity.HasMany(e => e.SimulationEvents)
                .WithOne(e => e.Session)
                .HasForeignKey(e => e.SessionId);

            entity.HasMany(e => e.EvaluationResults)
                .WithOne(e => e.Session)
                .HasForeignKey(e => e.SessionId);
        });

        modelBuilder.Entity<SimulationEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EventType).IsRequired();
        });

        modelBuilder.Entity<EvaluationResult>(entity =>
        {
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<Setting>(entity =>
        {
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Value).IsRequired();
        });
    }
}
