namespace ProdDoc.Web.Services.Entries;

/// <summary>
/// Pamięć ekranu przeglądania: filtry, strona i stan panelu filtrów.
/// Rejestrowana jako Scoped, czyli jedna na połączenie telefonu z aplikacją (obwód Blazor Server).
/// Po co: wejście w szczegóły wpisu i powrót "wstecz" nie może kasować filtrów.
/// Przeglądasz np. wszystkie wpisy jednej formy, jeden po drugim, więc po każdym powrocie
/// ustawianie filtra od nowa byłoby uciążliwe. Gdy telefon zerwie połączenie na dłużej niż
/// kilkanaście minut, stan znika, a lista startuje bez filtrów (to akceptujemy).
/// </summary>
public sealed class EntryBrowserState
{
    public string? InjectorKey { get; set; }
    public string? MoldKey { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    /// <summary>null = wszystkie, true = tylko "z robotem", false = tylko "bez robota".</summary>
    public bool? WorksWithRobot { get; set; }

    public int Page { get; set; } = 1;
    public bool FiltersOpen { get; set; }

    public EntryFilter ToFilter() => new(InjectorKey, MoldKey, From, To, WorksWithRobot);

    /// <summary>Ile filtrów jest ustawionych (do napisu na przycisku "Filtry (2)").</summary>
    public int ActiveFilterCount =>
        (string.IsNullOrWhiteSpace(InjectorKey) ? 0 : 1)
        + (string.IsNullOrWhiteSpace(MoldKey) ? 0 : 1)
        + (From is null ? 0 : 1)
        + (To is null ? 0 : 1)
        + (WorksWithRobot is null ? 0 : 1);

    public void ClearFilters()
    {
        InjectorKey = null;
        MoldKey = null;
        From = null;
        To = null;
        WorksWithRobot = null;
        Page = 1;
    }
}
