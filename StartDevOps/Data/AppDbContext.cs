using Microsoft.EntityFrameworkCore;
using StartDevOps.Models;

namespace StartDevOps.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<UserProfile> UserProfiles { get; set; }
    public DbSet<VmSession> VmSessions { get; set; }
    public DbSet<TerminalCommand> TerminalCommands { get; set; }
    public DbSet<PracticeTask> Tasks { get; set; }
    public DbSet<Laboratory> Laboratories { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username).HasMaxLength(100);
            entity.Property(e => e.DisplayName).HasMaxLength(200);
        });

        modelBuilder.Entity<VmSession>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Status).HasMaxLength(20);
        });

        modelBuilder.Entity<TerminalCommand>(entity =>
        {
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<PracticeTask>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(200);
        });

        modelBuilder.Entity<Laboratory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(200);
        });
    }
}
