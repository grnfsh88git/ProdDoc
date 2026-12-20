using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Tests.TestSupport;

public static class TestForms
{
    /// <summary>Minimalny poprawny formularz: wtryskarka (z robotem) i forma.</summary>
    public static DocumentationForm Valid()
    {
        var form = new DocumentationForm();
        form.SetInjector(new InjectorOption(3, 3, "STK 900", "Wittmann W843PRO-0921"));
        form.SetMold(new MoldOption("100403", "KB 16L stary - boczki krótkie [100403]"));
        return form;
    }

    public static FormItem Gripper(string key, string label, string? note = null)
        => new() { Key = key, Label = label, Note = note };
}
