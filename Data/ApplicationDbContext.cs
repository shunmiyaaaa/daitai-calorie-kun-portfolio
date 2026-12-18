using Calory.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

namespace Calory.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext(options), IDataProtectionKeyContext
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<MealEntry> MealEntries => Set<MealEntry>();
    public DbSet<MealItem> MealItems => Set<MealItem>();
    public DbSet<ExerciseEntry> ExerciseEntries => Set<ExerciseEntry>();
    public DbSet<AiDailyUsage> AiDailyUsages => Set<AiDailyUsage>();
    public DbSet<ApplicationSettings> ApplicationSettings => Set<ApplicationSettings>();
    public DbSet<AiGlobalDailyUsage> AiGlobalDailyUsages => Set<AiGlobalDailyUsage>();
    public DbSet<PendingEstimation> PendingEstimations => Set<PendingEstimation>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<UserProfile>().HasIndex(x => x.UserId).IsUnique();
        builder.Entity<MealEntry>().HasIndex(x => new { x.UserId, x.MealDate });
        builder.Entity<MealEntry>().HasIndex(x => new { x.UserId, x.IsFavorite });
        builder.Entity<ExerciseEntry>().HasIndex(x => new { x.UserId, x.ExerciseDate });
        builder.Entity<ExerciseEntry>().HasIndex(x => new { x.UserId, x.IsFavorite });
        builder.Entity<AiDailyUsage>().HasIndex(x => new { x.UserId, x.BusinessDate }).IsUnique();
        builder.Entity<AiGlobalDailyUsage>().HasIndex(x => x.BusinessDate).IsUnique();
        builder.Entity<PendingEstimation>().HasIndex(x => x.UserId).IsUnique();
        builder.Entity<AdminAuditLog>().HasIndex(x => x.CreatedAtUtc);
        builder.Entity<ApplicationSettings>().HasData(new ApplicationSettings { Id = 1, RegistrationLimit = Calory.Models.ApplicationSettings.DefaultRegistrationLimit, DailyAiUserLimit = Calory.Models.ApplicationSettings.DefaultDailyAiUserLimit, DailyAiGlobalLimit = Calory.Models.ApplicationSettings.DefaultDailyAiGlobalLimit });
        builder.Entity<MealEntry>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.MealEntryId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<UserProfile>().Property(x => x.HeightCm).HasPrecision(6, 2);
        builder.Entity<UserProfile>().Property(x => x.WeightKg).HasPrecision(6, 2);
    }
}
