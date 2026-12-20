namespace ProdDoc.Web.Models;

/// <summary>Nagłówek jednego wpisu dokumentacji (jedno uruchomienie/przezbrojenie).</summary>
public class Documentation
{
    public int Id { get; set; }

    /// <summary>Data i godzina dodania wpisu (czas serwera). Autora celowo nie zapisujemy.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>0 = roboczy (autozapis), 1 = zapisany.</summary>
    public DocumentationStatus Status { get; set; }

    /// <summary>
    /// Praca z robotem: true = z robotem, false = bez robota, null = nie wybrano.
    /// Null to trzeci stan, a nie "false": w szkicu znaczy "jeszcze nie wybrano",
    /// w starym zapisanym wpisie (sprzed tej opcji) "brak danych". Zapisany wpis musi mieć wybór
    /// (pilnuje tego walidator i ograniczenie CK_Documentations_RobotChoice w SQL).
    /// </summary>
    public bool? WorksWithRobot { get; set; }

    public List<DocumentationItem> Items { get; set; } = new();
}

public enum DocumentationStatus : byte
{
    Draft = 0,
    Saved = 1
}
