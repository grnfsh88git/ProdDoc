namespace ProdDoc.Web.Models;

/// <summary>
/// Jedna pozycja wpisu: wybór ze słownika + uwaga + opcjonalne zdjęcie.
/// Wszystkie sekcje formularza mają ten sam kształt, dlatego jedna klasa.
/// </summary>
public class DocumentationItem
{
    public int Id { get; set; }
    public int DocumentationId { get; set; }
    public DocumentationSection Section { get; set; }
    public short SortOrder { get; set; }

    /// <summary>Klucz ze słownika jako tekst (ID albo Numer formy). Null dla robota.</summary>
    public string? SourceKey { get; set; }

    /// <summary>Kopia nazwy z chwili zapisu (nie zmienia się, gdy słownik zostanie edytowany).</summary>
    public string? DisplayName { get; set; }

    /// <summary>Uwagi. Dla sekcji InjectorParameters zawsze null.</summary>
    public string? Note { get; set; }

    /// <summary>Nazwa pliku zdjęcia względem folderu głównego. Null = brak zdjęcia.</summary>
    public string? PhotoFileName { get; set; }
    public int? PhotoSizeBytes { get; set; }

    public Documentation? Documentation { get; set; }
}
