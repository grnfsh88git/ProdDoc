using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services;

/// <summary>Błąd walidacji: Field wskazuje pole (np. "Mold", "Grippers[1]", "Mold.Note"), Message jest dla użytkownika.</summary>
public sealed record ValidationError(string Field, string Message);

/// <summary>
/// Reguły zapisu końcowego. Wpis ROBOCZY nie jest walidowany (może być niepełny).
/// Obowiązkowe: wtryskarka, forma i wybór "z robotem / bez robota". Reszta opcjonalna, ale to co dodano, musi być kompletne.
/// </summary>
public static class DocumentationFormValidator
{
    /// <summary>Zgodne z kolumną Note nvarchar(2000).</summary>
    public const int MaxNoteLength = 2000;

    /// <summary>Bezpiecznik przed przypadkowym zalaniem formularza. Zmień, jeśli kiedyś będzie za mało.</summary>
    public const int MaxItemsPerList = 20;

    public static IReadOnlyList<ValidationError> Validate(DocumentationForm form)
    {
        var errors = new List<ValidationError>();

        if (!form.Injector.HasSelection) errors.Add(new("Injector", "Wybierz wtryskarkę."));
        if (!form.Mold.HasSelection) errors.Add(new("Mold", "Wybierz formę."));

        // Sprawdzamy "is null", a nie "!WorksWithRobot": false ("bez robota") to pełnoprawna odpowiedź.
        if (form.WorksWithRobot is null) errors.Add(new("WorksWithRobot", "Wybierz: z robotem albo bez robota."));

        CheckNote("Injector", form.Injector, errors);
        CheckNote("Robot", form.Robot, errors);
        CheckNote("Mold", form.Mold, errors);

        CheckList("Grippers", "Wybierz chwytak albo usuń ten wiersz.", form.Grippers, errors);
        CheckList("Peripherals", "Wybierz peryferia albo usuń ten wiersz.", form.Peripherals, errors);

        return errors;
    }

    private static void CheckNote(string field, FormItem item, List<ValidationError> errors)
    {
        var length = item.Note?.Length ?? 0;
        if (length > MaxNoteLength)
            errors.Add(new($"{field}.Note", $"Uwagi są za długie (maks. {MaxNoteLength} znaków, jest {length})."));
    }

    private static void CheckList(string field, string emptyRowMessage, List<FormItem> items, List<ValidationError> errors)
    {
        if (items.Count > MaxItemsPerList)
            errors.Add(new(field, $"Za dużo pozycji (maks. {MaxItemsPerList})."));

        for (var i = 0; i < items.Count; i++)
        {
            if (!items[i].HasSelection)
                errors.Add(new($"{field}[{i}]", emptyRowMessage));
            CheckNote($"{field}[{i}]", items[i], errors);
        }
    }
}
