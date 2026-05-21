// Data/MedicalContext.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Medical.Api.Entities;

namespace PetRescue.Medical.Api.Data;

public class MedicalContext : DbContext
{
    public MedicalContext(DbContextOptions<MedicalContext> options) : base(options) { }

    public DbSet<MedicalRecord> MedicalRecords => Set<MedicalRecord>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema("medical");

        mb.Entity<MedicalRecord>(b =>
        {
            b.ToTable("medical_records");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.AnimalId).HasColumnName("animal_id");
            b.Property(x => x.Disease).HasColumnName("disease").HasMaxLength(255).IsRequired();
            b.Property(x => x.Treatment).HasColumnName("treatment").HasMaxLength(255).IsRequired();
            b.Property(x => x.VisitDate).HasColumnName("visit_date");
            // Note: no index on disease in the baseline; controlled by sql/02_*.sql scripts.
        });
    }
}
