namespace ProdDoc.Web.Services.Entries;

// Modele do PRZEGLĄDANIA zapisanych wpisów. To lekkie, niezmienne obiekty (record) tylko do odczytu:
// komponenty nie widzą encji z bazy, tak samo jak przy słownikach (DictionaryOptions.cs).

/// <summary>
/// Ustawienia przeglądarki wpisów. Zmieniasz je tutaj w kodzie (wartości domyślne)
/// albo w ServiceCollectionExtensions, gdzie obiekt jest rejestrowany.
/// </summary>
public sealed class EntryBrowserOptions
{
    /// <summary>
    /// Ile miniaturek zdjęć pokazać na karcie wpisu na liście.
    /// 0 = tylko liczba zdjęć (ikona + "3"), bez miniaturek. Przydatne, gdy Wi-Fi na hali jest słabe.
    /// </summary>
    public int ThumbnailsPerEntry { get; set; } = 4;

    /// <summary>Domyślny rozmiar strony listy.</summary>
    public int PageSize { get; set; } = 20;

    /// <summary>Twardy limit rozmiaru strony (ochrona przed zbyt dużym zapytaniem).</summary>
    public const int MaxPageSize = 50;
}

/// <summary>
/// Filtry listy. Puste pole = bez filtra. Klucze to te same wartości, które zapisuje formularz
/// w kolumnie SourceKey (ID wtryskarki, numer formy). Zakres dat: oba końce włącznie (cały dzień "Do").
/// WorksWithRobot: null = wszystkie wpisy, true = tylko "z robotem", false = tylko "bez robota".
/// Wpisy bez danych (stare, sprzed tej opcji) łapie wyłącznie "wszystkie": ani "z robotem", ani "bez robota".
/// </summary>
public sealed record EntryFilter(
    string? InjectorKey = null,
    string? MoldKey = null,
    DateTime? From = null,
    DateTime? To = null,
    bool? WorksWithRobot = null)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(InjectorKey) && string.IsNullOrWhiteSpace(MoldKey)
        && From is null && To is null && WorksWithRobot is null;
}

/// <summary>
/// Napis dla wyboru "praca z robotem". Jedno miejsce dla listy i podglądu, żeby oba ekrany mówiły to samo.
/// Null to nie "bez robota": to stary wpis, w którym nikt na to pytanie nie odpowiadał.
/// </summary>
public static class RobotChoiceText
{
    public const string WithRobot = "Z robotem";
    public const string WithoutRobot = "Bez robota";
    public const string NoData = "brak danych";

    public static string For(bool? worksWithRobot) => worksWithRobot switch
    {
        true => WithRobot,
        false => WithoutRobot,
        null => NoData
    };
}

/// <summary>Jedna karta na liście wpisów.</summary>
/// <param name="Injector">Nazwa wtryskarki (kopia z chwili zapisu).</param>
/// <param name="Mold">Opis formy (kopia z chwili zapisu).</param>
/// <param name="WorksWithRobot">true = z robotem, false = bez robota, null = brak danych (stary wpis).</param>
/// <param name="PhotoCount">Ile pozycji wpisu ma zdjęcie.</param>
/// <param name="ThumbnailFileNames">
/// Nazwy plików pierwszych zdjęć (do miniaturek). Pusta lista, gdy ThumbnailsPerEntry = 0.
/// Adres obrazka: PhotoOptions.UrlFor(nazwa), czyli ten sam /photos, którego używa formularz.
/// </param>
public sealed record EntryListItem(
    int Id,
    DateTime CreatedAt,
    string? Injector,
    string? Mold,
    bool? WorksWithRobot,
    int PhotoCount,
    IReadOnlyList<string> ThumbnailFileNames);

/// <summary>Jedna pozycja wpisu w widoku szczegółów (wtryskarka, chwytak, peryferia itd.).</summary>
/// <param name="Label">Nazwa. Dla parametrów wtryskarki null (to samo zdjęcie, bez wyboru).</param>
/// <param name="PhotoMissing">Wpis wskazuje zdjęcie, ale pliku nie ma już na dysku.</param>
public sealed record EntryItemView(
    string? Label,
    string? Note,
    string? PhotoFileName,
    int? PhotoSizeBytes,
    bool PhotoMissing)
{
    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoFileName);
}

/// <summary>
/// Pełny wpis do podglądu. Pozycje pojedyncze mogą być null (sekcje opcjonalne albo bez robota).
/// WorksWithRobot: true = z robotem, false = bez robota, null = brak danych (stary wpis).
/// </summary>
public sealed record EntryDetails(
    int Id,
    DateTime CreatedAt,
    bool? WorksWithRobot,
    EntryItemView? Injector,
    EntryItemView? Robot,
    EntryItemView? Mold,
    EntryItemView? Parameters,
    IReadOnlyList<EntryItemView> Grippers,
    IReadOnlyList<EntryItemView> Peripherals);

/// <summary>Pozycja do listy rozwijanej filtra.</summary>
public sealed record FilterOption(string Key, string Label);

/// <summary>Opcje filtrów: tylko wtryskarki i formy, które faktycznie występują w zapisanych wpisach.</summary>
public sealed record EntryFilterOptions(
    IReadOnlyList<FilterOption> Injectors,
    IReadOnlyList<FilterOption> Molds);

/// <summary>Jedna strona wyników. Page to strona faktycznie zwrócona (po przycięciu do ostatniej).</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
