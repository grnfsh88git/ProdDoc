namespace ProdDoc.Web.Services.Entries;

/// <summary>
/// Przeglądanie ZAPISANYCH wpisów (status "zapisany"). Tylko odczyt: nic tu nie zmienia bazy.
/// Wpisy robocze z autozapisu są niewidoczne. Metody zwracają ServiceResult zamiast rzucać wyjątki.
/// </summary>
public interface IEntryQueryService
{
    /// <summary>Lista od najnowszych, z filtrami i stronicowaniem po stronie SQL.</summary>
    Task<ServiceResult<PagedResult<EntryListItem>>> SearchAsync(
        EntryFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Jeden wpis ze wszystkimi pozycjami. Brak wpisu albo wpis roboczy = błąd "nie znaleziono".</summary>
    Task<ServiceResult<EntryDetails>> GetAsync(int id, CancellationToken ct = default);

    /// <summary>Wtryskarki i formy do list rozwijanych filtra (z zapisanych wpisów, nie ze słownika "raporty").</summary>
    Task<ServiceResult<EntryFilterOptions>> GetFilterOptionsAsync(CancellationToken ct = default);
}
