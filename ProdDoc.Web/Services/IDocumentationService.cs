using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services;

/// <summary>Zapis wpisów dokumentacji. Wszystkie metody zwracają ServiceResult zamiast rzucać wyjątki.</summary>
public interface IDocumentationService
{
    /// <summary>
    /// Autozapis: tworzy wpis roboczy (draftId = null) albo aktualizuje istniejący.
    /// Bez walidacji, wpis może być niepełny. Zwraca ID wpisu.
    /// UI powinno wołać to tylko wtedy, gdy form.IsEmpty == false.
    /// </summary>
    Task<ServiceResult<int>> SaveDraftAsync(int? draftId, DocumentationForm form, CancellationToken ct = default);

    /// <summary>Zapis końcowy: waliduje, zapisuje ze statusem "zapisany" i ustawia datę dodania na teraz.</summary>
    Task<ServiceResult<int>> SaveFinalAsync(int? draftId, DocumentationForm form, CancellationToken ct = default);

    /// <summary>Wczytuje wpis roboczy (po powrocie z aparatu albo po zerwaniu połączenia).</summary>
    Task<ServiceResult<DocumentationForm>> LoadDraftAsync(int draftId, CancellationToken ct = default);
}
