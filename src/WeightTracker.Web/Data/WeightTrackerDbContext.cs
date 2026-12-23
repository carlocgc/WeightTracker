using Microsoft.EntityFrameworkCore;
using WeightTracker.Web.Models;
using WeightTracker.Web.Services;

namespace WeightTracker.Web.Data;

public sealed class WeightTrackerDbContext(
    DbContextOptions<WeightTrackerDbContext> options,
    ICurrentUser currentUser) : DbContext(options)
{
    public DbSet<User> Users { get; set; }

    public DbSet<EndedSession> EndedSessions { get; set; }

    public DbSet<WeightEntry> WeightEntries { get; set; }

    public DbSet<AppSettings> AppSettings { get; set; }

    public DbSet<Routine> Routines { get; set; }

    public DbSet<Workout> Workouts { get; set; }

    // Query filters read this property for each query, so they follow the signed-in user.
    public int CurrentUserId => currentUser.UserId;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AssignOwner();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AssignOwner();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AssignOwner()
    {
        foreach (var entry in ChangeTracker.Entries<IUserOwned>())
        {
            // A temporary value means the owner is a new user saved in this same call.
            if (entry.State == EntityState.Added
                && entry.Entity.UserId == 0
                && !entry.Property(nameof(IUserOwned.UserId)).IsTemporary)
            {
                entry.Entity.UserId = CurrentUserId;
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(user => user.UserName).HasMaxLength(User.MaximumNameLength).UseCollation("NOCASE");
            entity.HasIndex(user => user.UserName).IsUnique();
            entity.HasData(new User { Id = User.FirstUserId, UserName = "admin", IsAdmin = true });
        });

        modelBuilder.Entity<EndedSession>().Property(session => session.Id).HasMaxLength(32);

        modelBuilder.Entity<WeightEntry>(entity =>
        {
            entity.HasQueryFilter(weightEntry => weightEntry.UserId == CurrentUserId);
            entity.HasOne<User>().WithMany().HasForeignKey(weightEntry => weightEntry.UserId);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_WeightEntries_WeightKg_Valid",
                "CAST(WeightKg AS REAL) >= 0.1 AND CAST(WeightKg AS REAL) <= 1000 AND CAST(WeightKg AS REAL) = ROUND(CAST(WeightKg AS REAL), 3)"));
            entity.HasIndex(weightEntry => new { weightEntry.UserId, weightEntry.EntryDate }).IsUnique();
            entity.Property(weightEntry => weightEntry.WeightKg).HasPrecision(8, 3);
            entity.Property(weightEntry => weightEntry.Note).HasMaxLength(500);
        });

        modelBuilder.Entity<Routine>(entity =>
        {
            entity.HasQueryFilter(routine => routine.UserId == CurrentUserId);
            entity.HasOne<User>().WithMany().HasForeignKey(routine => routine.UserId);
            entity.Property(routine => routine.Name).HasMaxLength(Routine.MaximumNameLength);
        });

        modelBuilder.Entity<RoutineExercise>(entity =>
        {
            entity.HasOne<Routine>().WithMany(routine => routine.Exercises).HasForeignKey(exercise => exercise.RoutineId);
            entity.HasQueryFilter(exercise => Routines.Any(routine => routine.Id == exercise.RoutineId));
            entity.Property(exercise => exercise.ExerciseSlug).HasMaxLength(50);
        });

        modelBuilder.Entity<Workout>(entity =>
        {
            entity.HasQueryFilter(workout => workout.UserId == CurrentUserId);
            entity.HasOne<User>().WithMany().HasForeignKey(workout => workout.UserId);
            entity.HasIndex(workout => new { workout.UserId, workout.Date });
            entity.Property(workout => workout.Name).HasMaxLength(Routine.MaximumNameLength);
        });

        modelBuilder.Entity<WorkoutSet>(entity =>
        {
            entity.HasOne<Workout>().WithMany(workout => workout.Sets).HasForeignKey(set => set.WorkoutId);
            entity.HasQueryFilter(set => Workouts.Any(workout => workout.Id == set.WorkoutId));
            entity.Property(set => set.ExerciseSlug).HasMaxLength(50);
            entity.Property(set => set.WeightKg).HasPrecision(8, 3);
            entity.Property(set => set.Minutes).HasPrecision(6, 2);
            entity.Property(set => set.DistanceKm).HasPrecision(7, 3);
        });

        modelBuilder.Entity<AppSettings>(entity =>
        {
            entity.HasQueryFilter(settings => settings.UserId == CurrentUserId);
            entity.HasKey(settings => settings.UserId);
            entity.HasOne(settings => settings.User).WithOne().HasForeignKey<AppSettings>(settings => settings.UserId);
            entity.Property(settings => settings.DisplayUnit).HasMaxLength(2);
            entity.Property(settings => settings.GoalWeightKg).HasPrecision(8, 3);
            entity.Property(settings => settings.HeightCm).HasPrecision(4, 1);
            entity.Property(settings => settings.TimeZoneId).HasMaxLength(100);
            entity.Property(settings => settings.Theme).HasMaxLength(10);
        });
    }
}
