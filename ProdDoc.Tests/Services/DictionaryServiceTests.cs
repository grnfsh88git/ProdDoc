using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Source;
using ProdDoc.Web.Services;

namespace ProdDoc.Tests.Services;

/// <summary>
/// Testy logiki słowników na bazie w pamięci (EF InMemory). Nie dotykają prawdziwego SQL.
/// InMemory NIE sprawdza ograniczeń SQL (CHECK, indeksy unikalne), więc to wystarcza
/// do czyszczenia danych, ale nie do testów schematu. Schemat sprawdzasz skryptem SQL.
/// </summary>
public class DictionaryServiceTests
{
    /// <summary>Dwie niezależne bazy w pamięci (raporty i ProdDoc) i gotowy serwis.</summary>
    private sealed class Fixture
    {
        public IDbContextFactory<RaportyDbContext> Raporty { get; }
        public IDbContextFactory<ProdDocDbContext> ProdDoc { get; }

        public Fixture()
        {
            // Nazwa bazy musi być stała w obrębie testu, inaczej każdy kontekst dostałby pustą bazę.
            var raportyName = Guid.NewGuid().ToString();
            var prodDocName = Guid.NewGuid().ToString();
            var sp = new ServiceCollection()
                .AddDbContextFactory<RaportyDbContext>(o => o.UseInMemoryDatabase(raportyName))
                .AddDbContextFactory<ProdDocDbContext>(o => o.UseInMemoryDatabase(prodDocName))
                .BuildServiceProvider();
            Raporty = sp.GetRequiredService<IDbContextFactory<RaportyDbContext>>();
            ProdDoc = sp.GetRequiredService<IDbContextFactory<ProdDocDbContext>>();
        }

        public DictionaryService CreateService() =>
            new(Raporty, ProdDoc, NullLogger<DictionaryService>.Instance);
    }

    [Fact]
    public async Task Injectors_TrimNcharPadding_MapDashToNoRobot_AndSkipEmptyNames()
    {
        var f = new Fixture();
        await using (var db = f.Raporty.CreateDbContext())
        {
            // PadRight(50) odtwarza dopełnianie spacjami z kolumn nchar(50).
            db.Injectors.AddRange(
                new InjectorSource { Id = 5, Nr = 5, Name = "STK 900".PadRight(50), Robot = "-".PadRight(50) },
                new InjectorSource { Id = 3, Nr = 3, Name = "STK 900".PadRight(50), Robot = "Wittmann W843PRO-0921".PadRight(50) },
                new InjectorSource { Id = 9, Nr = 9, Name = "   ", Robot = null });   // pusta nazwa: ma zniknąć
            await db.SaveChangesAsync();
        }

        var result = await f.CreateService().GetInjectorsAsync();

        Assert.True(result.Success);
        var list = result.Value!;
        Assert.Equal(2, list.Count);
        Assert.Equal(3, list[0].Nr);                                  // sortowanie po numerze
        Assert.Equal("STK 900", list[0].Name);
        Assert.Equal("Wittmann W843PRO-0921", list[0].Robot);
        Assert.Null(list[1].Robot);                                   // "-" = bez robota
        Assert.Equal("5 · STK 900 · bez robota", list[1].Label);
    }

    [Fact]
    public async Task Molds_LabelDoesNotRepeatNumber_WhenDescriptionAlreadyContainsIt()
    {
        var f = new Fixture();
        await using (var db = f.Raporty.CreateDbContext())
        {
            db.Molds.AddRange(
                new MoldSource { Number = "100403", Description = "KB 16L stary - boczki krótkie [100403]" },
                new MoldSource { Number = "200", Description = "Pokrywka" },
                new MoldSource { Number = " ", Description = "forma bez numeru" });  // ma zniknąć
            await db.SaveChangesAsync();
        }

        var result = await f.CreateService().GetMoldsAsync();

        Assert.True(result.Success);
        var list = result.Value!;
        Assert.Equal(2, list.Count);
        Assert.Equal("KB 16L stary - boczki krótkie [100403]", list[0].Label);
        Assert.Equal("200 · Pokrywka", list[1].Label);
        Assert.Equal("100403", list[0].Number);
    }

    [Fact]
    public async Task Grippers_TrimNames_SkipEmpty_AndSort()
    {
        var f = new Fixture();
        await using (var db = f.Raporty.CreateDbContext())
        {
            db.Grippers.AddRange(
                new GripperSource { Id = 1, Name = "9881 pokrywki" },
                new GripperSource { Id = 2, Name = "  " },
                new GripperSource { Id = 3, Name = "9470 zapinka   " });
            await db.SaveChangesAsync();
        }

        var result = await f.CreateService().GetGrippersAsync();

        Assert.True(result.Success);
        Assert.Equal(new[] { "9470 zapinka", "9881 pokrywki" }, result.Value!.Select(g => g.Name));
    }

    [Fact]
    public async Task Peripherals_ReturnOnlyActive()
    {
        var f = new Fixture();
        await using (var db = f.ProdDoc.CreateDbContext())
        {
            db.Peripherals.AddRange(
                new Peripheral { Name = "Przenośnik", IsActive = true },
                new Peripheral { Name = "Stary chiller", IsActive = false });
            await db.SaveChangesAsync();
        }

        var result = await f.CreateService().GetPeripheralsAsync();

        Assert.True(result.Success);
        Assert.Single(result.Value!);
        Assert.Equal("Przenośnik", result.Value![0].Name);
    }

    [Fact]
    public async Task WhenDatabaseIsDown_ReturnsFriendlyError_InsteadOfThrowing()
    {
        var service = new DictionaryService(
            new ThrowingFactory<RaportyDbContext>(),
            new ThrowingFactory<ProdDocDbContext>(),
            NullLogger<DictionaryService>.Instance);

        var result = await service.GetInjectorsAsync();

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }
}
