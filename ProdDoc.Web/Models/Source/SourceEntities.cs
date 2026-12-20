namespace ProdDoc.Web.Models.Source;

/// <summary>dbo.lista_wtryskarek (baza raporty). Pola nchar(50) mają spacje na końcu: przycinamy w serwisie.</summary>
public class InjectorSource
{
    public int Id { get; set; }
    public int? Nr { get; set; }
    public string? Name { get; set; }    // kolumna "wtryskarka"
    public string? Robot { get; set; }   // kolumna "robot"; "-" = brak robota
}

/// <summary>
/// dbo.FORMY (baza raporty). Tabela nie ma klucza głównego, więc kluczem w EF jest numer formy.
/// To bezpieczne, bo sprawdzono, że numery są unikalne i bez NULL (956 wierszy, 956 unikalnych).
/// Gdyby ktoś kiedyś dodał formę bez numeru, lista form przestanie się ładować
/// (użytkownik zobaczy komunikat o błędzie, a szczegóły będą w logu).
/// </summary>
public class MoldSource
{
    public string Number { get; set; } = string.Empty;  // kolumna "Numer formy"
    public string? Description { get; set; }            // kolumna "Nazwa   Opis formy" (3 spacje w środku!)
}

/// <summary>dbo.art (baza raporty): lista chwytaków.</summary>
public class GripperSource
{
    public int Id { get; set; }
    public string? Name { get; set; }  // kolumna "art"
}
