// Data/AdoptersContext.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Adopters.Api.Entities;

namespace PetRescue.Adopters.Api.Data;

public class AdoptersContext : DbContext
{
    public AdoptersContext(DbContextOptions<AdoptersContext> options) : base(options) { }

    public DbSet<Adopter> Adopters => Set<Adopter>();
    public DbSet<Adoption> Adoptions => Set<Adoption>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema("adopters");

        mb.Entity<Adopter>(b =>
        {
            b.ToTable("adopters");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            b.Property(x => x.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
        });

        mb.Entity<Adoption>(b =>
        {
            b.ToTable("adoptions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.AnimalId).HasColumnName("animal_id");
            b.Property(x => x.AdopterId).HasColumnName("adopter_id");
            b.Property(x => x.AdoptionDate).HasColumnName("adoption_date");
        });
    }
}
