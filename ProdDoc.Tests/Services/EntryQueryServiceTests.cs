using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;
using ProdDoc.Web.Services.Entries;

namespace ProdDoc.Tests.Services;

/// <summary>
/// Przeglądanie wpisów na bazie w pamięci (EF InMemory), tak jak DocumentationServiceTests.
/// Sprawdzamy logikę zapytań: status, kolejność, filtry, stronicowanie, miniaturki, zdjęcia.
/// </summary>
public class EntryQueryServiceTests
{
    private sealed class Fixture
    {
        public IDbContextFactory<ProdDocDbContext> Factory { get; }
        public FakePhotoStorage Storage { get; } = new();
        public EntryBrowserOptions Options { get; } = new() { ThumbnailsPerEntry = 4 };
        public EntryQueryService Service { get; }

        public Fixture()
        {
            var dbName = Guid.NewGuid().ToString();
            Factory = new ServiceCollection()
                .AddDbContextFactory<ProdDocDbContext>(o => o.UseInMemoryDatabase(dbName))
                .BuildServiceProvider()
                .GetRequiredService<IDbContextFactory<ProdDocDbContext>>();
            Service = new EntryQueryService(Factory, Storage, Options, NullLogger<EntryQueryService>.Instance);
        }

        /// <summary>Dodaje wpis z wtryskarką i formą. Zwraca Id.</summary>
        public async Task<int> AddEntryAsync(
            DateTime createdAt,
            string injectorKey = "3", string injectorName = "STK 900",
            string moldKey = "100403", string moldName = "Forma A",
            bool? worksWithRobot = null,
            DocumentationStatus status = DocumentationStatus.Saved,
            params DocumentationItem[] extra)
        {
            var doc = new Documentation { CreatedAt = createdAt, Status = status, WorksWithRobot = worksWithRobot };
            doc.Items.Add(Item(DocumentationSection.Injector, 0, injectorKey, injectorName));
            doc.Items.Add(Item(DocumentationSection.Mold, 0, moldKey, moldName));
            doc.Items.AddRange(extra);

            await using var db = Factory.CreateDbContext();
            db.Documentations.Add(doc);
            await db.SaveChangesAsync();
            return doc.Id;
        }
    }

    private static DocumentationItem Item(
        DocumentationSection section, short order, string? key, string? name,
        string? note = null, string? photo = null) => new()
        {
            Section = section,
            SortOrder = order,
            SourceKey = key,
            DisplayName = name,
            Note = note,
            PhotoFileName = photo,
            PhotoSizeBytes = photo is null ? null : 100
        };

    private static readonly EntryFilter NoFilter = new();

    // ---------- lista ----------

    [Fact]
    public async Task Search_ShowsOnlySavedEntries_NewestFirst()
    {
        var f = new Fixture();
        var older = await f.AddEntryAsync(new DateTime(2026, 12, 1, 8, 0, 0));
        var newer = await f.AddEntryAsync(new DateTime(2026, 12, 10, 8, 0, 0));
        await f.AddEntryAsync(new DateTime(2026, 12, 15, 8, 0, 0), status: DocumentationStatus.Draft);

        var result = await f.Service.SearchAsync(NoFilter, 1, 20);

        Assert.True(result.Success);
        Assert.Equal(2, result.Value!.Total);
        Assert.Equal(new[] { newer, older }, result.Value.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Search_ReturnsInjectorAndMoldNames()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorName: "STK 900", moldName: "Pokrywka 5L");

        var item = (await f.Service.SearchAsync(NoFilter, 1, 20)).Value!.Items.Single();

        Assert.Equal("STK 900", item.Injector);
        Assert.Equal("Pokrywka 5L", item.Mold);
    }

    [Fact]
    public async Task Search_EmptyDatabase_ReturnsEmptyPage()
    {
        var f = new Fixture();

        var result = await f.Service.SearchAsync(NoFilter, 1, 20);

        Assert.True(result.Success);
        Assert.Empty(result.Value!.Items);
        Assert.Equal(0, result.Value.Total);
        Assert.Equal(1, result.Value.Page);
    }

    // ---------- filtry ----------

    [Fact]
    public async Task Search_FilterByInjector_ReturnsOnlyThatInjector()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "3");
        var wanted = await f.AddEntryAsync(new DateTime(2026, 12, 2), injectorKey: "7", injectorName: "Engel 7");

        var result = await f.Service.SearchAsync(new EntryFilter(InjectorKey: "7"), 1, 20);

        Assert.Equal(wanted, result.Value!.Items.Single().Id);
    }

    [Fact]
    public async Task Search_FilterByMold_ReturnsOnlyThatMold()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), moldKey: "100403");
        var wanted = await f.AddEntryAsync(new DateTime(2026, 12, 2), moldKey: "200555", moldName: "Forma B");

        var result = await f.Service.SearchAsync(new EntryFilter(MoldKey: "200555"), 1, 20);

        Assert.Equal(wanted, result.Value!.Items.Single().Id);
    }

    [Fact]
    public async Task Search_FiltersCombineWithAnd()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "3", moldKey: "A");
        await f.AddEntryAsync(new DateTime(2026, 12, 2), injectorKey: "7", moldKey: "A");
        var wanted = await f.AddEntryAsync(new DateTime(2026, 12, 3), injectorKey: "3", moldKey: "B");

        var result = await f.Service.SearchAsync(new EntryFilter(InjectorKey: "3", MoldKey: "B"), 1, 20);

        Assert.Equal(wanted, result.Value!.Items.Single().Id);
    }

    [Fact]
    public async Task Search_DateRange_ToIncludesWholeLastDay()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 9, 23, 59, 0));      // dzień przed zakresem
        var inFirst = await f.AddEntryAsync(new DateTime(2026, 12, 10, 0, 0, 0));    // początek zakresu
        var inLast = await f.AddEntryAsync(new DateTime(2026, 12, 12, 23, 59, 0));   // koniec ostatniego dnia
        await f.AddEntryAsync(new DateTime(2026, 12, 13, 0, 0, 0));       // dzień po zakresie

        // Użytkownik wybiera same daty, więc godzina w filtrze jest nieistotna.
        var filter = new EntryFilter(From: new DateTime(2026, 12, 10, 13, 0, 0), To: new DateTime(2026, 12, 12));
        var result = await f.Service.SearchAsync(filter, 1, 20);

        Assert.Equal(new[] { inLast, inFirst }, result.Value!.Items.Select(i => i.Id));
    }

    // ---------- praca z robotem ----------

    // Trzy wpisy: z robotem, bez robota i stary bez danych (NULL).
    private static async Task<(int With, int Without, int NoData)> AddRobotTrioAsync(Fixture f) => (
        await f.AddEntryAsync(new DateTime(2026, 12, 1), worksWithRobot: true),
        await f.AddEntryAsync(new DateTime(2026, 12, 2), worksWithRobot: false),
        await f.AddEntryAsync(new DateTime(2026, 12, 3), worksWithRobot: null));

    [Fact]
    public async Task Search_RobotFilterYes_ReturnsOnlyWithRobot()
    {
        var f = new Fixture();
        var ids = await AddRobotTrioAsync(f);

        var result = await f.Service.SearchAsync(new EntryFilter(WorksWithRobot: true), 1, 20);

        Assert.Equal(ids.With, result.Value!.Items.Single().Id);
    }

    // "Bez robota" (false) nie może łapać starych wpisów z NULL: to dwie różne odpowiedzi.
    [Fact]
    public async Task Search_RobotFilterNo_ReturnsOnlyWithoutRobot_NotNoData()
    {
        var f = new Fixture();
        var ids = await AddRobotTrioAsync(f);

        var result = await f.Service.SearchAsync(new EntryFilter(WorksWithRobot: false), 1, 20);

        Assert.Equal(ids.Without, result.Value!.Items.Single().Id);
    }

    [Fact]
    public async Task Search_NoRobotFilter_ReturnsAllIncludingNoData()
    {
        var f = new Fixture();
        var ids = await AddRobotTrioAsync(f);

        var result = await f.Service.SearchAsync(NoFilter, 1, 20);

        Assert.Equal(new[] { ids.NoData, ids.Without, ids.With }, result.Value!.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Search_RobotFilterCombinesWithOtherFilters()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "3", worksWithRobot: true);
        var wanted = await f.AddEntryAsync(new DateTime(2026, 12, 2), injectorKey: "7", worksWithRobot: true);
        await f.AddEntryAsync(new DateTime(2026, 12, 3), injectorKey: "7", worksWithRobot: false);

        var result = await f.Service.SearchAsync(new EntryFilter(InjectorKey: "7", WorksWithRobot: true), 1, 20);

        Assert.Equal(wanted, result.Value!.Items.Single().Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Search_ListItem_CarriesRobotChoice(bool? choice)
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), worksWithRobot: choice);

        var item = (await f.Service.SearchAsync(NoFilter, 1, 20)).Value!.Items.Single();

        Assert.Equal(choice, item.WorksWithRobot);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Get_Details_CarriesRobotChoice(bool? choice)
    {
        var f = new Fixture();
        var id = await f.AddEntryAsync(new DateTime(2026, 12, 1), worksWithRobot: choice);

        var details = (await f.Service.GetAsync(id)).Value!;

        Assert.Equal(choice, details.WorksWithRobot);
    }

    [Fact]
    public void RobotChoiceText_DistinguishesWithoutRobotFromNoData()
    {
        Assert.Equal("Z robotem", RobotChoiceText.For(true));
        Assert.Equal("Bez robota", RobotChoiceText.For(false));
        Assert.Equal("brak danych", RobotChoiceText.For(null));
    }

    [Fact]
    public async Task Search_FilterWithNoMatches_ReturnsEmptyResult()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "3");

        var result = await f.Service.SearchAsync(new EntryFilter(InjectorKey: "999"), 1, 20);

        Assert.True(result.Success);
        Assert.Empty(result.Value!.Items);
    }

    // ---------- stronicowanie ----------

    [Fact]
    public async Task Search_Paging_SplitsPagesWithoutOverlap()
    {
        var f = new Fixture();
        for (var day = 1; day <= 5; day++)
            await f.AddEntryAsync(new DateTime(2026, 12, day));

        var page1 = (await f.Service.SearchAsync(NoFilter, 1, 2)).Value!;
        var page2 = (await f.Service.SearchAsync(NoFilter, 2, 2)).Value!;
        var page3 = (await f.Service.SearchAsync(NoFilter, 3, 2)).Value!;

        Assert.Equal(5, page1.Total);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(new[] { 2, 2, 1 }, new[] { page1.Items.Count, page2.Items.Count, page3.Items.Count });
        var allIds = page1.Items.Concat(page2.Items).Concat(page3.Items).Select(i => i.Id).ToList();
        Assert.Equal(allIds.Count, allIds.Distinct().Count());
    }

    [Fact]
    public async Task Search_PageBeyondLast_ReturnsLastPage()
    {
        var f = new Fixture();
        for (var day = 1; day <= 3; day++)
            await f.AddEntryAsync(new DateTime(2026, 12, day));

        // Użytkownik był na stronie 5, zawęził filtr i wyników jest tylko na 2 strony.
        var result = (await f.Service.SearchAsync(NoFilter, 5, 2)).Value!;

        Assert.Equal(2, result.Page);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task Search_PageSizeAboveLimit_IsClamped()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1));

        var result = (await f.Service.SearchAsync(NoFilter, 1, 100000)).Value!;

        Assert.Equal(EntryBrowserOptions.MaxPageSize, result.PageSize);
    }

    // ---------- zdjęcia na liście ----------

    private static DocumentationItem[] Photos(params string[] fileNames) =>
        fileNames.Select((name, i) => Item(DocumentationSection.Gripper, (short)i, "g" + i, "Chwytak " + i, photo: name)).ToArray();

    [Fact]
    public async Task Search_CountsAllPhotos_AndLimitsThumbnails()
    {
        var f = new Fixture { };
        f.Options.ThumbnailsPerEntry = 2;
        await f.AddEntryAsync(new DateTime(2026, 12, 1), extra: Photos("a.jpg", "b.jpg", "c.jpg"));

        var item = (await f.Service.SearchAsync(NoFilter, 1, 20)).Value!.Items.Single();

        Assert.Equal(3, item.PhotoCount);
        Assert.Equal(new[] { "a.jpg", "b.jpg" }, item.ThumbnailFileNames);
    }

    [Fact]
    public async Task Search_ThumbnailsDisabled_KeepsCountButNoFileNames()
    {
        var f = new Fixture();
        f.Options.ThumbnailsPerEntry = 0;   // wersja "tylko liczba"
        await f.AddEntryAsync(new DateTime(2026, 12, 1), extra: Photos("a.jpg", "b.jpg"));

        var item = (await f.Service.SearchAsync(NoFilter, 1, 20)).Value!.Items.Single();

        Assert.Equal(2, item.PhotoCount);
        Assert.Empty(item.ThumbnailFileNames);
    }

    [Fact]
    public async Task Search_EntryWithoutPhotos_HasZeroCountAndNoThumbnails()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1));

        var item = (await f.Service.SearchAsync(NoFilter, 1, 20)).Value!.Items.Single();

        Assert.Equal(0, item.PhotoCount);
        Assert.Empty(item.ThumbnailFileNames);
    }

    // ---------- szczegóły ----------

    [Fact]
    public async Task Get_SavedEntry_GroupsItemsBySectionInOrder()
    {
        var f = new Fixture();
        f.Storage.Files.Add("g1.jpg");
        var id = await f.AddEntryAsync(new DateTime(2026, 12, 1), extra: new[]
        {
            Item(DocumentationSection.Robot, 0, null, "Wittmann W843"),
            Item(DocumentationSection.Gripper, 1, "g2", "Chwytak drugi", note: "uwaga 2"),
            Item(DocumentationSection.Gripper, 0, "g1", "Chwytak pierwszy", photo: "g1.jpg"),
            Item(DocumentationSection.Peripheral, 0, "1", "Przenośnik"),
            Item(DocumentationSection.InjectorParameters, 0, null, null, photo: "g1.jpg"),
        });

        var details = (await f.Service.GetAsync(id)).Value!;

        Assert.Equal("STK 900", details.Injector!.Label);
        Assert.Equal("Wittmann W843", details.Robot!.Label);
        Assert.Equal("Forma A", details.Mold!.Label);
        Assert.Equal(new[] { "Chwytak pierwszy", "Chwytak drugi" }, details.Grippers.Select(g => g.Label));
        Assert.Equal("uwaga 2", details.Grippers[1].Note);
        Assert.Single(details.Peripherals);
        Assert.True(details.Parameters!.HasPhoto);
        Assert.Null(details.Parameters.Label);
    }

    [Fact]
    public async Task Get_OptionalSectionsMissing_AreNullOrEmpty()
    {
        var f = new Fixture();
        var id = await f.AddEntryAsync(new DateTime(2026, 12, 1));

        var details = (await f.Service.GetAsync(id)).Value!;

        Assert.Null(details.Robot);
        Assert.Null(details.Parameters);
        Assert.Empty(details.Grippers);
        Assert.Empty(details.Peripherals);
    }

    [Fact]
    public async Task Get_PhotoFileMissingOnDisk_SetsPhotoMissing()
    {
        var f = new Fixture();
        f.Storage.Files.Add("exists.jpg");   // drugiego pliku celowo nie ma na "dysku"
        var id = await f.AddEntryAsync(new DateTime(2026, 12, 1), extra: new[]
        {
            Item(DocumentationSection.Gripper, 0, "a", "Z plikiem", photo: "exists.jpg"),
            Item(DocumentationSection.Gripper, 1, "b", "Bez pliku", photo: "gone.jpg"),
            Item(DocumentationSection.Peripheral, 0, "c", "Bez zdjęcia"),
        });

        var details = (await f.Service.GetAsync(id)).Value!;

        Assert.False(details.Grippers[0].PhotoMissing);
        Assert.True(details.Grippers[1].PhotoMissing);
        Assert.True(details.Grippers[1].HasPhoto);
        Assert.False(details.Peripherals[0].HasPhoto);
        Assert.False(details.Peripherals[0].PhotoMissing);
    }

    [Fact]
    public async Task Get_DraftEntry_IsNotFound()
    {
        var f = new Fixture();
        var id = await f.AddEntryAsync(new DateTime(2026, 12, 1), status: DocumentationStatus.Draft);

        var result = await f.Service.GetAsync(id);

        Assert.False(result.Success);
        Assert.Equal("Nie znaleziono wpisu.", result.ErrorMessage);
    }

    [Fact]
    public async Task Get_UnknownId_IsNotFound()
    {
        var f = new Fixture();

        var result = await f.Service.GetAsync(12345);

        Assert.False(result.Success);
        Assert.Equal("Nie znaleziono wpisu.", result.ErrorMessage);
    }

    // ---------- opcje filtrów ----------

    [Fact]
    public async Task FilterOptions_OnlyFromSavedEntries_DistinctAndSortedByLabel()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "7", injectorName: "Engel", moldKey: "M1", moldName: "Zeta");
        await f.AddEntryAsync(new DateTime(2026, 12, 2), injectorKey: "3", injectorName: "Arburg", moldKey: "M1", moldName: "Zeta");
        await f.AddEntryAsync(new DateTime(2026, 12, 3), injectorKey: "3", injectorName: "Arburg", moldKey: "M2", moldName: "Alfa");
        // Szkic nie może dodać opcji, których nie ma w zapisanych wpisach.
        await f.AddEntryAsync(new DateTime(2026, 12, 4), injectorKey: "99", injectorName: "Szkic",
            moldKey: "M9", moldName: "Szkic", status: DocumentationStatus.Draft);

        var options = (await f.Service.GetFilterOptionsAsync()).Value!;

        Assert.Equal(new[] { "Arburg", "Engel" }, options.Injectors.Select(o => o.Label));
        Assert.Equal(new[] { "3", "7" }, options.Injectors.Select(o => o.Key));
        Assert.Equal(new[] { "Alfa", "Zeta" }, options.Molds.Select(o => o.Label));
    }

    [Fact]
    public async Task FilterOptions_SameKeyWithRenamedLabel_UsesNewestLabel()
    {
        var f = new Fixture();
        await f.AddEntryAsync(new DateTime(2026, 11, 1), injectorKey: "3", injectorName: "STK 900 (stara nazwa)");
        await f.AddEntryAsync(new DateTime(2026, 12, 1), injectorKey: "3", injectorName: "STK 900");

        var options = (await f.Service.GetFilterOptionsAsync()).Value!;

        var injector = Assert.Single(options.Injectors);
        Assert.Equal("STK 900", injector.Label);
    }

    // ---------- awaria bazy ----------

    [Fact]
    public async Task AllMethods_DatabaseDown_ReturnFriendlyErrorInsteadOfThrowing()
    {
        var service = new EntryQueryService(
            new ThrowingFactory<ProdDocDbContext>(), new FakePhotoStorage(),
            new EntryBrowserOptions(), NullLogger<EntryQueryService>.Instance);

        var search = await service.SearchAsync(NoFilter, 1, 20);
        var get = await service.GetAsync(1);
        var options = await service.GetFilterOptionsAsync();

        Assert.False(search.Success);
        Assert.False(get.Success);
        Assert.False(options.Success);
        Assert.False(string.IsNullOrWhiteSpace(search.ErrorMessage));
        Assert.DoesNotContain("niedostępna", search.ErrorMessage!, StringComparison.OrdinalIgnoreCase); // bez szczegółów technicznych dla użytkownika
    }
}
