using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Data;
using ProdDoc.Web.Models;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Web.Services.Entries;

/// <summary>
/// Odczyt zapisanych wpisów dla ekranu przeglądania. Ten sam wzorzec co DocumentationService:
/// krótki kontekst z fabryki, błąd do logu + czytelny komunikat dla użytkownika.
/// Wszystkie zapytania są AsNoTracking (tylko odczyt, EF nie śledzi zmian, więc jest szybciej).
/// Nazwy wtryskarki, formy itd. bierzemy z KOPII zapisanej we wpisie (DisplayName),
/// więc przeglądanie nie dotyka bazy "raporty" i działa, gdy tamta baza jest niedostępna.
/// </summary>
public sealed class EntryQueryService : IEntryQueryService
{
    /// <summary>Komunikat dla wpisu, którego nie ma (albo jest roboczy). UI po nim odróżnia to od awarii bazy.</summary>
    public const string NotFoundMessage = "Nie znaleziono wpisu.";

    private readonly IDbContextFactory<ProdDocDbContext> _factory;
    private readonly IPhotoStorage _storage;
    private readonly EntryBrowserOptions _options;
    private readonly ILogger<EntryQueryService> _logger;

    public EntryQueryService(
        IDbContextFactory<ProdDocDbContext> factory,
        IPhotoStorage storage,
        EntryBrowserOptions options,
        ILogger<EntryQueryService> logger)
    {
        _factory = factory;
        _storage = storage;
        _options = options;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<EntryListItem>>> SearchAsync(
        EntryFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        try
        {
            pageSize = Math.Clamp(pageSize, 1, EntryBrowserOptions.MaxPageSize);

            await using var db = await _factory.CreateDbContextAsync(ct);

            // Tylko zapisane wpisy: szkice z autozapisu nie mają się pokazywać na liście.
            var query = ApplyFilter(
                db.Documentations.AsNoTracking().Where(d => d.Status == DocumentationStatus.Saved),
                filter);

            var total = await query.CountAsync(ct);

            // Gdy filtr zawęzi wyniki, a użytkownik był na dalszej stronie: pokazujemy ostatnią istniejącą.
            var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            page = Math.Clamp(page, 1, lastPage);

            // Jedno zapytanie: nagłówki + nazwy wtryskarki i formy + liczba zdjęć.
            // Kolejność: najnowsze na górze; po Id, żeby wpisy z tą samą sekundą nie "skakały" między stronami.
            var rows = await query
                .OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(d => new
                {
                    d.Id,
                    d.CreatedAt,
                    Injector = d.Items.Where(i => i.Section == DocumentationSection.Injector)
                                      .Select(i => i.DisplayName).FirstOrDefault(),
                    Mold = d.Items.Where(i => i.Section == DocumentationSection.Mold)
                                  .Select(i => i.DisplayName).FirstOrDefault(),
                    d.WorksWithRobot,
                    PhotoCount = d.Items.Count(i => i.PhotoFileName != null)
                })
                .ToListAsync(ct);

            var thumbnails = await LoadThumbnailsAsync(db, rows.Select(r => r.Id).ToList(), ct);

            var items = rows
                .Select(r => new EntryListItem(
                    r.Id, r.CreatedAt, r.Injector, r.Mold, r.WorksWithRobot, r.PhotoCount,
                    thumbnails.GetValueOrDefault(r.Id) ?? (IReadOnlyList<string>)Array.Empty<string>()))
                .ToList();

            return ServiceResult<PagedResult<EntryListItem>>.Ok(new PagedResult<EntryListItem>(items, total, page, pageSize));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nie udało się pobrać listy wpisów (filtr: {@Filter}, strona {Page})", filter, page);
            return ServiceResult<PagedResult<EntryListItem>>.Fail(
                "Nie udało się pobrać listy wpisów. Spróbuj ponownie za chwilę. Jeśli błąd się powtarza, daj znać działowi automatyki.");
        }
    }

    public async Task<ServiceResult<EntryDetails>> GetAsync(int id, CancellationToken ct = default)
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var doc = await db.Documentations.AsNoTracking()
                .Include(d => d.Items)
                .FirstOrDefaultAsync(d => d.Id == id && d.Status == DocumentationStatus.Saved, ct);

            if (doc is null)
                return ServiceResult<EntryDetails>.Fail(NotFoundMessage);

            var items = doc.Items.OrderBy(i => i.SortOrder).ToList();

            var details = new EntryDetails(
                doc.Id,
                doc.CreatedAt,
                doc.WorksWithRobot,
                Injector: Single(items, DocumentationSection.Injector),
                Robot: Single(items, DocumentationSection.Robot),
                Mold: Single(items, DocumentationSection.Mold),
                Parameters: Single(items, DocumentationSection.InjectorParameters),
                Grippers: Many(items, DocumentationSection.Gripper),
                Peripherals: Many(items, DocumentationSection.Peripheral));

            return ServiceResult<EntryDetails>.Ok(details);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nie udało się wczytać wpisu {EntryId}", id);
            return ServiceResult<EntryDetails>.Fail(
                "Nie udało się wczytać wpisu. Spróbuj ponownie za chwilę. Jeśli błąd się powtarza, daj znać działowi automatyki.");
        }
    }

    public async Task<ServiceResult<EntryFilterOptions>> GetFilterOptionsAsync(CancellationToken ct = default)
    {
        try
        {
            await using var db = await _factory.CreateDbContextAsync(ct);

            var injectors = await LoadFilterOptionsAsync(db, DocumentationSection.Injector, ct);
            var molds = await LoadFilterOptionsAsync(db, DocumentationSection.Mold, ct);

            return ServiceResult<EntryFilterOptions>.Ok(new EntryFilterOptions(injectors, molds));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nie udało się pobrać opcji filtrów");
            return ServiceResult<EntryFilterOptions>.Fail(
                "Nie udało się pobrać list do filtrów. Listę wpisów nadal możesz przeglądać bez filtrów.");
        }
    }

    // ---------- pomocnicze ----------

    /// <summary>
    /// Filtry łączymy przez AND. Wtryskarka i forma: "istnieje pozycja tej sekcji o tym kluczu".
    /// Zakres dat: "Do" obejmuje cały dzień (do północy następnego dnia, bez niej).
    /// Praca z robotem: porównanie z NULL w SQL nigdy nie jest prawdziwe, więc filtr "z robotem" i "bez robota"
    /// sam odrzuca stare wpisy bez danych. To zamierzone: nie wiemy, jak było, więc nie zgadujemy.
    /// </summary>
    private static IQueryable<Documentation> ApplyFilter(IQueryable<Documentation> query, EntryFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.InjectorKey))
        {
            var key = filter.InjectorKey.Trim();
            query = query.Where(d => d.Items.Any(i => i.Section == DocumentationSection.Injector && i.SourceKey == key));
        }

        if (!string.IsNullOrWhiteSpace(filter.MoldKey))
        {
            var key = filter.MoldKey.Trim();
            query = query.Where(d => d.Items.Any(i => i.Section == DocumentationSection.Mold && i.SourceKey == key));
        }

        if (filter.WorksWithRobot is { } worksWithRobot)
            query = query.Where(d => d.WorksWithRobot == worksWithRobot);

        if (filter.From is { } dateFrom)
        {
            var start = dateFrom.Date;
            query = query.Where(d => d.CreatedAt >= start);
        }

        if (filter.To is { } dateTo)
        {
            var endExclusive = dateTo.Date.AddDays(1);
            query = query.Where(d => d.CreatedAt < endExclusive);
        }

        return query;
    }

    /// <summary>
    /// Miniaturki: drugie, małe zapytanie tylko o zdjęcia wpisów z bieżącej strony.
    /// ThumbnailsPerEntry = 0 wyłącza je całkiem (nie ma wtedy żadnego dodatkowego zapytania).
    /// Kolejność jak w formularzu: sekcja, potem numer wiersza.
    /// </summary>
    private async Task<Dictionary<int, IReadOnlyList<string>>> LoadThumbnailsAsync(
        ProdDocDbContext db, List<int> entryIds, CancellationToken ct)
    {
        var result = new Dictionary<int, IReadOnlyList<string>>();
        if (_options.ThumbnailsPerEntry <= 0 || entryIds.Count == 0) return result;

        var photos = await db.DocumentationItems.AsNoTracking()
            .Where(i => entryIds.Contains(i.DocumentationId) && i.PhotoFileName != null)
            .OrderBy(i => i.DocumentationId).ThenBy(i => i.Section).ThenBy(i => i.SortOrder)
            .Select(i => new { i.DocumentationId, FileName = i.PhotoFileName! })
            .ToListAsync(ct);

        foreach (var group in photos.GroupBy(p => p.DocumentationId))
            result[group.Key] = group.Take(_options.ThumbnailsPerEntry).Select(p => p.FileName).ToList();

        return result;
    }

    /// <summary>
    /// Wartości filtra z zapisanych wpisów. Ta sama wtryskarka może mieć w starych wpisach inną nazwę
    /// (słownik zmieniono w SQL), więc grupujemy po kluczu i bierzemy nazwę z NAJNOWSZEGO wpisu.
    /// Dane są małe (kilkadziesiąt do kilkuset wpisów), więc grupowanie robimy w pamięci.
    /// </summary>
    private static async Task<IReadOnlyList<FilterOption>> LoadFilterOptionsAsync(
        ProdDocDbContext db, DocumentationSection section, CancellationToken ct)
    {
        var rows = await db.DocumentationItems.AsNoTracking()
            .Where(i => i.Section == section
                        && i.SourceKey != null && i.DisplayName != null
                        && i.Documentation!.Status == DocumentationStatus.Saved)
            .Select(i => new { Key = i.SourceKey!, Label = i.DisplayName!, CreatedAt = i.Documentation!.CreatedAt })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.Key)
            .Select(g => g.OrderByDescending(r => r.CreatedAt).First())
            .Select(r => new FilterOption(r.Key, r.Label.Trim()))
            .OrderBy(o => o.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private EntryItemView? Single(List<DocumentationItem> items, DocumentationSection section)
    {
        var item = items.FirstOrDefault(i => i.Section == section);
        return item is null ? null : ToView(item);
    }

    private IReadOnlyList<EntryItemView> Many(List<DocumentationItem> items, DocumentationSection section) =>
        items.Where(i => i.Section == section).Select(ToView).ToList();

    private EntryItemView ToView(DocumentationItem item) => new(
        item.DisplayName,
        item.Note,
        item.PhotoFileName,
        item.PhotoSizeBytes,
        // Plik mógł zniknąć z dysku (ręczne sprzątanie, awaria). Widok pokaże "brak pliku" zamiast pustej ramki.
        PhotoMissing: !string.IsNullOrWhiteSpace(item.PhotoFileName) && !_storage.Exists(item.PhotoFileName));
}
