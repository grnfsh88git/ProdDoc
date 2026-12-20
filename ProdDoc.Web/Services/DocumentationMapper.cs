using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services;

/// <summary>
/// Tłumaczy formularz (pamięć) na wiersze bazy i z powrotem. Cała wiedza o tym,
/// które pozycje trafiają do SQL, jest tutaj, w jednym miejscu.
/// </summary>
public static class DocumentationMapper
{
    // Limity zgodne z kolumnami w sql/01_create_proddoc.sql.
    private const int MaxKeyLength = 100;
    private const int MaxLabelLength = 400;

    /// <summary>
    /// Formularz -> pozycje do zapisu. Pomijamy pozycje bez wybranej wartości,
    /// bo SQL (CHECK) by je odrzucił. Wyjątek: parametry wtryskarki, zapisywane tylko ze zdjęciem.
    /// Teksty obcinamy do limitów kolumn, żeby autozapis nie wywalił się na zbyt długiej nazwie.
    /// </summary>
    public static List<DocumentationItem> ToItems(DocumentationForm form)
    {
        var items = new List<DocumentationItem>();

        AddSingle(items, DocumentationSection.Injector, form.Injector);
        AddSingle(items, DocumentationSection.Robot, form.Robot);
        AddSingle(items, DocumentationSection.Mold, form.Mold);
        AddList(items, DocumentationSection.Gripper, form.Grippers);
        AddList(items, DocumentationSection.Peripheral, form.Peripherals);

        if (form.InjectorParameters.HasPhoto)
            items.Add(Create(DocumentationSection.InjectorParameters, 0, form.InjectorParameters, includeNote: false));

        return items;
    }

    /// <summary>
    /// Wpis z bazy (nagłówek + pozycje) -> formularz (wczytanie wpisu roboczego).
    /// Nagłówek niesie wybór "praca z robotem", który nie jest pozycją, więc bierzemy cały wpis.
    /// </summary>
    public static DocumentationForm ToForm(Documentation doc)
    {
        var form = new DocumentationForm { WorksWithRobot = doc.WorksWithRobot };

        foreach (var item in doc.Items.OrderBy(i => i.SortOrder))
        {
            var formItem = new FormItem
            {
                Key = item.SourceKey,
                Label = item.DisplayName,
                Note = item.Note,
                PhotoFileName = item.PhotoFileName,
                PhotoSizeBytes = item.PhotoSizeBytes
            };

            switch (item.Section)
            {
                case DocumentationSection.Injector: form.Injector = formItem; break;
                case DocumentationSection.Robot: form.Robot = formItem; break;
                case DocumentationSection.Mold: form.Mold = formItem; break;
                case DocumentationSection.InjectorParameters: form.InjectorParameters = formItem; break;
                case DocumentationSection.Gripper: form.Grippers.Add(formItem); break;
                case DocumentationSection.Peripheral: form.Peripherals.Add(formItem); break;
            }
        }

        return form;
    }

    private static void AddSingle(List<DocumentationItem> items, DocumentationSection section, FormItem formItem)
    {
        if (formItem.HasSelection) items.Add(Create(section, 0, formItem));
    }

    private static void AddList(List<DocumentationItem> items, DocumentationSection section, List<FormItem> formItems)
    {
        short order = 0;
        foreach (var formItem in formItems.Where(f => f.HasSelection))
            items.Add(Create(section, order++, formItem));
    }

    private static DocumentationItem Create(DocumentationSection section, short order, FormItem f, bool includeNote = true) => new()
    {
        Section = section,
        SortOrder = order,
        SourceKey = Truncate(f.Key?.Trim(), MaxKeyLength),
        DisplayName = Truncate(f.Label?.Trim(), MaxLabelLength),
        Note = includeNote ? Truncate(NullIfBlank(f.Note), DocumentationFormValidator.MaxNoteLength) : null,
        PhotoFileName = f.HasPhoto ? f.PhotoFileName : null,
        PhotoSizeBytes = f.HasPhoto ? f.PhotoSizeBytes : null
    };

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max];
}
