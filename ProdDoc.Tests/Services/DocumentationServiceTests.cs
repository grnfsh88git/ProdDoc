using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Forms;
using ProdDoc.Web.Services;

namespace ProdDoc.Tests.Services;

/// <summary>
/// Zapis wpisów na bazie w pamięci (EF InMemory). InMemory NIE pilnuje ograniczeń SQL
/// (CHECK, unikalny indeks), więc testujemy logikę serwisu, a nie schemat.
/// Schemat sprawdzasz skryptem sql/01_create_proddoc.sql na prawdziwym SQL Server.
/// </summary>
public class DocumentationServiceTests
{
    private sealed class Fixture
    {
        public IDbContextFactory<ProdDocDbContext> Factory { get; }
        public MutableTimeProvider Time { get; } = new();
        public DocumentationService Service { get; }

        public Fixture()
        {
            var dbName = Guid.NewGuid().ToString();   // jedna baza na test, wspólna dla wszystkich kontekstów
            Factory = new ServiceCollection()
                .AddDbContextFactory<ProdDocDbContext>(o => o.UseInMemoryDatabase(dbName))
                .BuildServiceProvider()
                .GetRequiredService<IDbContextFactory<ProdDocDbContext>>();
            Service = new DocumentationService(Factory, Time, NullLogger<DocumentationService>.Instance);
        }

        public async Task<Documentation> GetSingleDocAsync()
        {
            await using var db = Factory.CreateDbContext();
            return await db.Documentations.Include(d => d.Items).SingleAsync();
        }
    }

    [Fact]
    public async Task SaveDraft_NewForm_CreatesDraftWithAllItems()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.Grippers.Add(TestForms.Gripper("6125", "9881 pokrywki", "zakładać od lewej"));
        form.Peripherals.Add(TestForms.Gripper("1", "Przenośnik taśmowy"));

        var result = await f.Service.SaveDraftAsync(null, form);

        Assert.True(result.Success);
        var doc = await f.GetSingleDocAsync();
        Assert.Equal(DocumentationStatus.Draft, doc.Status);
        Assert.Equal(5, doc.Items.Count);    // wtryskarka, robot, forma, chwytak, peryferia
        var robot = doc.Items.Single(i => i.Section == DocumentationSection.Robot);
        Assert.Equal("Wittmann W843PRO-0921", robot.DisplayName);
        Assert.Null(robot.SourceKey);
        Assert.Equal("zakładać od lewej", doc.Items.Single(i => i.Section == DocumentationSection.Gripper).Note);
    }

    [Fact]
    public async Task SaveDraft_AllowsIncompleteForm()
    {
        var f = new Fixture();
        var form = new DocumentationForm();
        form.SetMold(new MoldOption("200", "Pokrywka"));   // brak wtryskarki: wpis roboczy może być niepełny

        var result = await f.Service.SaveDraftAsync(null, form);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task SaveDraft_Resave_UpdatesSameEntry_AndRemovesDeletedRows()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.Grippers.Add(TestForms.Gripper("1", "chwytak A"));
        form.Grippers.Add(TestForms.Gripper("2", "chwytak B"));
        var id = (await f.Service.SaveDraftAsync(null, form)).Value;

        form.Grippers.RemoveAt(0);                         // użytkownik usuwa pierwszy chwytak
        form.Mold.Note = "nowa uwaga";
        var second = await f.Service.SaveDraftAsync(id, form);

        Assert.True(second.Success);
        Assert.Equal(id, second.Value);
        var doc = await f.GetSingleDocAsync();             // nadal jeden wpis
        var grippers = doc.Items.Where(i => i.Section == DocumentationSection.Gripper).ToList();
        Assert.Single(grippers);
        Assert.Equal("chwytak B", grippers[0].DisplayName);
        Assert.Equal("nowa uwaga", doc.Items.Single(i => i.Section == DocumentationSection.Mold).Note);
    }

    // ---------- praca z robotem (nagłówek wpisu) ----------

    // Trzy stany muszą przejść zapis i wczytanie bez zamiany: "bez robota" (false) nie może wrócić jako
    // "nie wybrano" (null) ani odwrotnie.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task SaveDraft_RobotChoice_SurvivesSaveAndLoad(bool? choice)
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.WorksWithRobot = choice;

        var id = (await f.Service.SaveDraftAsync(null, form)).Value;
        var loaded = await f.Service.LoadDraftAsync(id);

        Assert.Equal(choice, (await f.GetSingleDocAsync()).WorksWithRobot);
        Assert.True(loaded.Success);
        Assert.Equal(choice, loaded.Value!.WorksWithRobot);
    }

    [Fact]
    public async Task SaveDraft_Resave_UpdatesRobotChoice()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.WorksWithRobot = null;
        var id = (await f.Service.SaveDraftAsync(null, form)).Value;

        form.WorksWithRobot = false;                       // użytkownik wybiera "bez robota"
        await f.Service.SaveDraftAsync(id, form);
        Assert.False((await f.GetSingleDocAsync()).WorksWithRobot);

        form.WorksWithRobot = true;                        // i zmienia zdanie
        await f.Service.SaveDraftAsync(id, form);
        Assert.True((await f.GetSingleDocAsync()).WorksWithRobot);
    }

    [Fact]
    public async Task SaveFinal_WithoutRobotChoice_ReturnsError_AndWritesNothing()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.WorksWithRobot = null;

        var result = await f.Service.SaveFinalAsync(null, form);

        Assert.False(result.Success);
        Assert.Contains("robot", result.ErrorMessage);
        await using var db = f.Factory.CreateDbContext();
        Assert.Empty(await db.Documentations.ToListAsync());
    }

    [Fact]
    public async Task SaveFinal_StoresRobotChoice_FromDraftToSaved()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.WorksWithRobot = null;
        var id = (await f.Service.SaveDraftAsync(null, form)).Value;   // szkic bez wyboru jest dozwolony

        form.WorksWithRobot = false;
        var result = await f.Service.SaveFinalAsync(id, form);

        Assert.True(result.Success);
        var doc = await f.GetSingleDocAsync();
        Assert.Equal(DocumentationStatus.Saved, doc.Status);
        Assert.False(doc.WorksWithRobot);
    }

    [Fact]
    public async Task SaveDraft_SkipsRowsWithoutSelection()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.Grippers.Add(new FormItem());

        await f.Service.SaveDraftAsync(null, form);

        var doc = await f.GetSingleDocAsync();
        Assert.DoesNotContain(doc.Items, i => i.Section == DocumentationSection.Gripper);
    }

    [Fact]
    public async Task SaveDraft_Parameters_SavedOnlyWithPhoto_AndNeverWithNote()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.InjectorParameters.Note = "to nie ma się zapisać";

        var id = (await f.Service.SaveDraftAsync(null, form)).Value;
        Assert.DoesNotContain((await f.GetSingleDocAsync()).Items, i => i.Section == DocumentationSection.InjectorParameters);

        form.InjectorParameters.PhotoFileName = "param.jpg";
        form.InjectorParameters.PhotoSizeBytes = 1234;
        await f.Service.SaveDraftAsync(id, form);

        var item = (await f.GetSingleDocAsync()).Items.Single(i => i.Section == DocumentationSection.InjectorParameters);
        Assert.Equal("param.jpg", item.PhotoFileName);
        Assert.Null(item.Note);
    }

    [Fact]
    public async Task SaveDraft_TruncatesTooLongLabel_InsteadOfFailing()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.Grippers.Add(TestForms.Gripper("1", new string('a', 500)));

        var result = await f.Service.SaveDraftAsync(null, form);

        Assert.True(result.Success);
        var gripper = (await f.GetSingleDocAsync()).Items.Single(i => i.Section == DocumentationSection.Gripper);
        Assert.Equal(400, gripper.DisplayName!.Length);
    }

    [Fact]
    public async Task SaveFinal_ValidForm_MarksSaved_AndSetsAddedTimeToNow()
    {
        var f = new Fixture();
        f.Time.Now = new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
        var id = (await f.Service.SaveDraftAsync(null, TestForms.Valid())).Value;

        f.Time.Now = new DateTimeOffset(2026, 12, 18, 12, 30, 0, TimeSpan.Zero);
        var result = await f.Service.SaveFinalAsync(id, TestForms.Valid());

        Assert.True(result.Success);
        var doc = await f.GetSingleDocAsync();
        Assert.Equal(DocumentationStatus.Saved, doc.Status);
        Assert.Equal(new DateTime(2026, 12, 18, 12, 30, 0), doc.CreatedAt);
    }

    [Fact]
    public async Task SaveFinal_InvalidForm_ReturnsError_AndWritesNothing()
    {
        var f = new Fixture();

        var result = await f.Service.SaveFinalAsync(null, new DocumentationForm());

        Assert.False(result.Success);
        Assert.Contains("wtryskarkę", result.ErrorMessage);
        await using var db = f.Factory.CreateDbContext();
        Assert.Empty(await db.Documentations.ToListAsync());
    }

    [Fact]
    public async Task SavedEntry_CannotBeChangedAgain()
    {
        var f = new Fixture();
        var id = (await f.Service.SaveFinalAsync(null, TestForms.Valid())).Value;

        var result = await f.Service.SaveDraftAsync(id, TestForms.Valid());

        Assert.False(result.Success);
    }

    [Fact]
    public async Task LoadDraft_RestoresFormExactlyAsSaved()
    {
        var f = new Fixture();
        var form = TestForms.Valid();
        form.Injector.Note = "uwaga do wtryskarki";
        form.Grippers.Add(TestForms.Gripper("6125", "9881 pokrywki", "zakładać od lewej"));
        var id = (await f.Service.SaveDraftAsync(null, form)).Value;

        var loaded = await f.Service.LoadDraftAsync(id);

        Assert.True(loaded.Success);
        var restored = loaded.Value!;
        Assert.Equal("3", restored.Injector.Key);
        Assert.Equal("uwaga do wtryskarki", restored.Injector.Note);
        Assert.Equal("Wittmann W843PRO-0921", restored.Robot.Label);
        Assert.Equal("100403", restored.Mold.Key);
        Assert.Equal("9881 pokrywki", restored.Grippers.Single().Label);
        Assert.Equal("zakładać od lewej", restored.Grippers.Single().Note);
    }

    [Fact]
    public async Task LoadDraft_MissingOrAlreadySaved_ReturnsFail()
    {
        var f = new Fixture();
        var savedId = (await f.Service.SaveFinalAsync(null, TestForms.Valid())).Value;

        Assert.False((await f.Service.LoadDraftAsync(999)).Success);
        Assert.False((await f.Service.LoadDraftAsync(savedId)).Success);
    }

    [Fact]
    public async Task WhenDatabaseIsDown_ReturnsFriendlyErrors_InsteadOfThrowing()
    {
        var service = new DocumentationService(
            new ThrowingFactory<ProdDocDbContext>(), new MutableTimeProvider(), NullLogger<DocumentationService>.Instance);

        var save = await service.SaveFinalAsync(null, TestForms.Valid());
        var load = await service.LoadDraftAsync(1);

        Assert.False(save.Success);
        Assert.False(string.IsNullOrWhiteSpace(save.ErrorMessage));
        Assert.False(load.Success);
    }
}
