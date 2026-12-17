using BonfireSms.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace BonfireSms.Api.Data;

public class BonfireDbContext(DbContextOptions<BonfireDbContext> options) : DbContext(options)
{
    public DbSet<Cadet> Cadets => Set<Cadet>();
    public DbSet<CadetQualification> CadetQualifications => Set<CadetQualification>();
    public DbSet<WeaponsHandlingTest> WeaponsHandlingTests => Set<WeaponsHandlingTest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cadet>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.CIN)
                .IsUnique()
                .HasFilter("\"CIN\" <> ''");

            entity.HasMany(c => c.Qualifications)
                .WithOne()
                .HasForeignKey(q => q.CadetId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(c => c.WeaponsHandlingTests)
                .WithOne()
                .HasForeignKey(w => w.CadetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CadetQualification>(entity =>
        {
            entity.HasKey(q => q.Id);
        });

        modelBuilder.Entity<WeaponsHandlingTest>(entity =>
        {
            entity.HasKey(w => w.Id);
        });
    }
}
