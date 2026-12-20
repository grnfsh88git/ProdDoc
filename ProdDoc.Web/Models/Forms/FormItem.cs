namespace ProdDoc.Web.Models.Forms;

/// <summary>
/// Jedna pozycja formularza: wybór ze słownika + uwaga + opcjonalne zdjęcie.
/// Przechowujemy KLUCZ i KOPIĘ NAZWY (nie obiekt słownika), dzięki czemu wpis roboczy
/// da się odtworzyć bez ponownego czytania list.
/// </summary>
public class FormItem
{
    /// <summary>Stały identyfikator w pamięci. Razor używa go w @key, żeby przy usuwaniu wiersza listy nie pomieszać pól.</summary>
    public Guid ClientId { get; } = Guid.NewGuid();

    /// <summary>ID wtryskarki / chwytaka / peryferii albo numer formy (jako tekst). Null dla robota.</summary>
    public string? Key { get; set; }

    /// <summary>Nazwa do pokazania, kopia z chwili wyboru.</summary>
    public string? Label { get; set; }

    public string? Note { get; set; }

    /// <summary>Nazwa pliku zdjęcia (ustawia serwis zdjęć). Null = bez zdjęcia.</summary>
    public string? PhotoFileName { get; set; }
    public int? PhotoSizeBytes { get; set; }

    public bool HasSelection => !string.IsNullOrWhiteSpace(Label);
    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoFileName);

    /// <summary>Pusty = użytkownik niczego tu nie wpisał ani nie wybrał.</summary>
    public bool IsEmpty => !HasSelection && !HasPhoto && string.IsNullOrWhiteSpace(Note);

    public void Select(string? key, string? label)
    {
        Key = key;
        Label = label;
    }
}
