namespace ProdDoc.Web.Models;

/// <summary>Nagłówek jednego wpisu dokumentacji (jedno uruchomienie/przezbrojenie).</summary>
public class Documentation
{
    public int Id { get; set; }

    /// <summary>Data i godzina dodania wpisu (czas serwera). Autora celowo nie zapisujemy.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>0 = roboczy (autozapis), 1 = zapisany.</summary>
    public DocumentationStatus Status { get; set; }

    public List<DocumentationItem> Items { get; set; } = new();
    public bool? HasRobot { get; set; }
}

public enum DocumentationStatus : byte
{
    Draft = 0,
    Saved = 1
}
