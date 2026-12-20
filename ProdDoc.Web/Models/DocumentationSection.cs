namespace ProdDoc.Web.Models;

/// <summary>
/// Rodzaj pozycji we wpisie dokumentacji. Wartości liczbowe są zapisane w SQL
/// (kolumna Section), więc NIE zmieniaj numerów istniejących wartości.
/// Nową sekcję formularza dodajesz na końcu z kolejnym numerem.
/// </summary>
public enum DocumentationSection : byte
{
    Injector = 1,            // Wtryskarka (z niej wynika robot)
    Robot = 2,
    Mold = 3,                // Forma
    Gripper = 4,             // Chwytak (może być wiele)
    Peripheral = 5,          // Peryferia (może być wiele)
    InjectorParameters = 6   // Zarezerwowane: na razie tylko zdjęcie
}
