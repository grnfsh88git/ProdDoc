using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Models;

namespace ProdDoc.Web.Data;

/// <summary>
/// Nasza własna baza "ProdDoc". Schemat tworzy ręcznie sql/01_create_proddoc.sql,
/// a EF go tylko mapuje (bez migracji). Zmiana schematu = zmiana skryptu SQL + tego pliku.
/// </summary>
public class ProdDocDbContext : DbContext
{
    public ProdDocDbContext(DbContextOptions<ProdDocDbContext> options) : base(options) { }

    public DbSet<Documentation> Documentations => Set<Documentation>();
    public DbSet<DocumentationItem> DocumentationItems => Set<DocumentationItem>();
    public DbSet<Peripheral> Peripherals => Set<Peripheral>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Documentation>(e =>
        {
            e.ToTable("Documentations");
            // Datę dostarcza TimeProvider (czas VM; IIS i SQL są na jednej maszynie).
            // Domyślna wartość w tabeli SQL zostaje tylko jako zabezpieczenie przy ręcznych INSERT-ach.
            e.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").ValueGeneratedNever();
            e.HasMany(x => x.Items)
             .WithOne(i => i.Documentation)
             .HasForeignKey(i => i.DocumentationId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DocumentationItem>(e =>
        {
            e.ToTable("DocumentationItems");
            // Długości zgodne ze skryptem SQL: EF użyje ich do walidacji i podpowiedzi.
            e.Property(x => x.SourceKey).HasMaxLength(100);
            e.Property(x => x.DisplayName).HasMaxLength(400);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.PhotoFileName).HasMaxLength(260);
        });

        modelBuilder.Entity<Peripheral>(e =>
        {
            e.ToTable("Peripherals");
            e.Property(x => x.Name).HasMaxLength(50);
        });
    }
}
