// Data/AnimalsContext.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Animals.Api.Entities;

namespace PetRescue.Animals.Api.Data;

public class AnimalsContext : DbContext
{
    public AnimalsContext(DbContextOptions<AnimalsContext> options) : base(options) { }

    public DbSet<Animal> Animals => Set<Animal>();
    public DbSet<Shelter> Shelters => Set<Shelter>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // The whole context lives in the 'animals' schema. This is the shared-DB
        // separate-schema approach we chose for slice 2.
        mb.HasDefaultSchema("animals");

        mb.Entity<Shelter>(b =>
        {
            b.ToTable("shelters");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            b.Property(x => x.Location).HasColumnName("location").HasMaxLength(255).IsRequired();
        });

        mb.Entity<Animal>(b =>
        {
            b.ToTable("animals");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            b.Property(x => x.Species).HasColumnName("species").HasMaxLength(255).IsRequired();
            b.Property(x => x.MicrochipCode).HasColumnName("microchip_code").HasMaxLength(100).IsRequired();
            b.Property(x => x.Status).HasColumnName("status").HasMaxLength(50).HasDefaultValue("Available");
            b.Property(x => x.ShelterId).HasColumnName("shelter_id");
            b.HasOne(x => x.Shelter).WithMany(x => x.Animals).HasForeignKey(x => x.ShelterId);
        });
    }
}
