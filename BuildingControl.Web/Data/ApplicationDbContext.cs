using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BuildingControl.Web.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<SensorSample> SensorSamples => Set<SensorSample>();
        public DbSet<LoginEvent> LoginEvents => Set<LoginEvent>();
        public DbSet<AlarmLimit> AlarmLimits => Set<AlarmLimit>();
        public DbSet<AlarmEvent> AlarmEvents => Set<AlarmEvent>();
        public DbSet<CommandLog> CommandLogs => Set<CommandLog>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<SensorSample>(e =>
            {
                e.Property(s => s.Topic).HasMaxLength(128);
                e.Property(s => s.Unit).HasMaxLength(16);
                e.Property(s => s.SavedBy).HasMaxLength(256);
                e.HasIndex(s => new { s.Topic, s.MeasuredAtUtc });
            });
            builder.Entity<AlarmLimit>(e =>
            {
                e.Property(a => a.Topic).HasMaxLength(128);
                e.HasIndex(a => a.Topic).IsUnique();
            });
            builder.Entity<AlarmEvent>(e =>
            {
                e.Property(a => a.Topic).HasMaxLength(128);
                e.HasIndex(a => a.TimeUtc);
            });
            builder.Entity<CommandLog>(e =>
            {
                e.HasIndex(c => c.CommandId);
                e.HasIndex(c => c.IssuedAtUtc);
            });
        }
    }
}
