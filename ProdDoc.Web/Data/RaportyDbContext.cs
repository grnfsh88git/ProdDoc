using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Models.Source;

namespace ProdDoc.Web.Data;

/// <summary>
/// Dostęp do ISTNIEJĄCEJ bazy "raporty": tylko odczyt słowników (wtryskarki, formy, chwytaki).
/// Aplikacja niczego tu nie tworzy ani nie zapisuje. Prawdziwym zabezpieczeniem jest
/// uprawnienie SELECT dla konta puli aplikacji na tych 3 tabelach (patrz sql/02_grant_apppool.sql),
/// a nie kod C#.
/// </summary>
public class RaportyDbContext : DbContext
{
    public RaportyDbContext(DbContextOptions<RaportyDbContext> options) : base(options) { }

    public DbSet<InjectorSource> Injectors => Set<InjectorSource>();
    public DbSet<MoldSource> Molds => Set<MoldSource>();
    public DbSet<GripperSource> Grippers => Set<GripperSource>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InjectorSource>(e =>
        {
            e.ToTable("lista_wtryskarek", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID");
            e.Property(x => x.Nr).HasColumnName("nr");
            e.Property(x => x.Name).HasColumnName("wtryskarka");
            e.Property(x => x.Robot).HasColumnName("robot");
        });

        modelBuilder.Entity<MoldSource>(e =>
        {
            e.ToTable("FORMY", "dbo");
            e.HasKey(x => x.Number);
            e.Property(x => x.Number).HasColumnName("Numer formy");
            // Dokładnie 3 spacje między "Nazwa" i "Opis" (LEN kolumny = 18). Zmiana choćby jednej spacji = błąd "Invalid column name".
            e.Property(x => x.Description).HasColumnName("Nazwa   Opis formy");
        });

        modelBuilder.Entity<GripperSource>(e =>
        {
            e.ToTable("art", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID");
            e.Property(x => x.Name).HasColumnName("art");
        });
    }
}
