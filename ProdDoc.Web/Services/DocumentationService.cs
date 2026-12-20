using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services;

/// <summary>
/// Zapis i wczytanie wpisów dokumentacji w bazie ProdDoc.
/// Wzorzec: krótki kontekst z fabryki, jeden SaveChanges (EF robi z niego jedną transakcję
/// i sam ponawia przy chwilowej awarii), błędy do logu + czytelny komunikat dla użytkownika.
/// </summary>
public sealed class DocumentationService : IDocumentationService
{
    private readonly IDbContextFactory<ProdDocDbContext> _factory;
    private readonly TimeProvider _time;
    private readonly ILogger<DocumentationService> _logger;

    public DocumentationService(
        IDbContextFactory<ProdDocDbContext> factory,
        TimeProvider time,
        ILogger<DocumentationService> logger)
    {
        _factory = factory;
        _time = time;
        _logger = logger;
    }

    public Task<ServiceResult<int>> SaveDraftAsync(int? draftId, DocumentationForm form, CancellationToken ct = default)
        => PersistAsync(draftId, form, DocumentationStatus.Draft, ct);

    public Task<ServiceResult<int>> SaveFinalAsync(int? draftId, DocumentationForm form, CancellationToken ct = default)
    {
        // Druga linia obrony: UI waliduje samo (żeby podświetlić pola), ale serwis nie ufa nikomu.
        var errors = DocumentationFormValidator.Validate(form);
        if (errors.Count > 0)
            return Task.FromResult(ServiceResult<int>.Fail(string.Join(" ", errors.Select(e => e.Message))));

        return PersistAsync(draftId, form, DocumentationStatus.Saved, ct);
    }

    public async Task<ServiceResult<DocumentationForm>> LoadDraftAsync(int draftId, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var doc = await db.Documentations.AsNoTracking()
                .Include(d => d.Items)
                .FirstOrDefaultAsync(d => d.Id == draftId && d.Status == DocumentationStatus.Draft, ct);

            return doc is null
                ? ServiceResult<DocumentationForm>.Fail("Nie znaleziono wpisu roboczego.")
                : ServiceResult<DocumentationForm>.Ok(DocumentationMapper.ToForm(doc));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nie udało się wczytać wpisu roboczego {DraftId}", draftId);
            return ServiceResult<DocumentationForm>.Fail(
                "Nie udało się wczytać wpisu roboczego. Spróbuj ponownie za chwilę.");
        }
    }

    private async Task<ServiceResult<int>> PersistAsync(
        int? draftId, DocumentationForm form, DocumentationStatus targetStatus, CancellationToken ct)
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var wanted = DocumentationMapper.ToItems(form);
            var now = _time.GetLocalNow().DateTime;

            Documentation doc;
            if (draftId is null)
            {
                doc = new Documentation
                {
                    CreatedAt = now,
                    Status = targetStatus,
                    WorksWithRobot = form.WorksWithRobot,
                    Items = wanted
                };
                db.Documentations.Add(doc);
            }
            else
            {
                var existing = await db.Documentations.Include(d => d.Items)
                    .FirstOrDefaultAsync(d => d.Id == draftId, ct);

                if (existing is null)
                    return ServiceResult<int>.Fail("Nie znaleziono wpisu roboczego. Mógł zostać usunięty.");
                if (existing.Status == DocumentationStatus.Saved)
                    return ServiceResult<int>.Fail("Ten wpis jest już zapisany i nie można go zmieniać.");

                doc = existing;
                SyncItems(db, doc, wanted);
                doc.Status = targetStatus;
                doc.WorksWithRobot = form.WorksWithRobot;   // nagłówek nie jest pozycją, więc SyncItems go nie obejmuje
                // Data dodania = moment zapisu końcowego (a nie pierwszego autozapisu).
                if (targetStatus == DocumentationStatus.Saved) doc.CreatedAt = now;
            }

            await db.SaveChangesAsync(ct);
            return ServiceResult<int>.Ok(doc.Id);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Błąd zapisu wpisu dokumentacji (draftId={DraftId}, status={Status})", draftId, targetStatus);
            return ServiceResult<int>.Fail(
                "Nie udało się zapisać wpisu (brak połączenia z bazą albo błąd zapisu). Dane zostały na ekranie, spróbuj ponownie za chwilę.");
        }
    }

    /// <summary>
    /// Aktualizacja w miejscu: pozycje dopasowujemy po parze (sekcja, kolejność).
    /// Pasujące nadpisujemy, brakujące dokładamy, nadmiarowe kasujemy.
    /// To unika kasowania i wstawiania tej samej pozycji w jednym zapisie
    /// (kolizja z unikalnym indeksem UX_DocItems_SingleSections) i zachowuje ID pozycji.
    /// </summary>
    private static void SyncItems(ProdDocDbContext db, Documentation doc, List<DocumentationItem> wanted)
    {
        var existing = doc.Items.ToDictionary(i => (i.Section, i.SortOrder));

        foreach (var item in wanted)
        {
            if (existing.Remove((item.Section, item.SortOrder), out var current))
            {
                current.SourceKey = item.SourceKey;
                current.DisplayName = item.DisplayName;
                current.Note = item.Note;
                current.PhotoFileName = item.PhotoFileName;
                current.PhotoSizeBytes = item.PhotoSizeBytes;
            }
            else
            {
                doc.Items.Add(item);
            }
        }

        // To, co zostało w słowniku, nie ma już odpowiednika w formularzu.
        db.DocumentationItems.RemoveRange(existing.Values);
    }
}
