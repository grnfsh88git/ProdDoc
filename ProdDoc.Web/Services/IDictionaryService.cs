using ProdDoc.Web.Models;

namespace ProdDoc.Web.Services;

/// <summary>
/// Słowniki do list rozwijanych. Zwracamy całe listy (kilkaset wierszy), a filtrowanie
/// po wpisanym tekście robi komponent w pamięci. To szybsze niż zapytanie na każdy znak.
/// </summary>
public interface IDictionaryService
{
    Task<ServiceResult<IReadOnlyList<InjectorOption>>> GetInjectorsAsync(CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<MoldOption>>> GetMoldsAsync(CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<GripperOption>>> GetGrippersAsync(CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<PeripheralOption>>> GetPeripheralsAsync(CancellationToken ct = default);
}
