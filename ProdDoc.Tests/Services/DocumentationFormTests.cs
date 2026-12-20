using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Models;
using ProdDoc.Web.Models.Forms;
using ProdDoc.Web.Services;

namespace ProdDoc.Tests.Services;

/// <summary>Walidacja formularza i zachowanie modelu (bez bazy i bez Blazora).</summary>
public class DocumentationFormTests
{
    // ---------- walidacja ----------

    [Fact]
    public void EmptyForm_RequiresInjectorMoldAndRobotChoice()
    {
        var errors = DocumentationFormValidator.Validate(new DocumentationForm());

        Assert.Equal(3, errors.Count);
        Assert.Contains(errors, e => e.Field == "Injector");
        Assert.Contains(errors, e => e.Field == "Mold");
        Assert.Contains(errors, e => e.Field == "WorksWithRobot");
    }

    [Fact]
    public void RobotChoice_NotChosen_IsRejected()
    {
        var form = TestForms.Valid();
        form.WorksWithRobot = null;

        var errors = DocumentationFormValidator.Validate(form);

        Assert.Single(errors);
        Assert.Equal("WorksWithRobot", errors[0].Field);
    }

    // "Bez robota" (false) to pełnoprawna odpowiedź. Ten test pilnuje, żeby nikt nie zamienił
    // sprawdzenia "is null" na "!WorksWithRobot" (wtedy "bez robota" byłoby uznane za brak wyboru).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RobotChoice_EitherAnswer_IsAccepted(bool answer)
    {
        var form = TestForms.Valid();
        form.WorksWithRobot = answer;

        Assert.Empty(DocumentationFormValidator.Validate(form));
    }

    // Wtryskarka bez robota w słowniku i odpowiedź "z robotem" to tylko ostrzeżenie w UI, nie błąd zapisu.
    [Fact]
    public void RobotChoice_WithInjectorWithoutRobot_IsNotARejection()
    {
        var form = TestForms.Valid();
        form.SetInjector(new InjectorOption(5, 5, "STK 900", null));
        form.WorksWithRobot = true;

        Assert.Empty(DocumentationFormValidator.Validate(form));
    }

    [Fact]
    public void MinimalForm_IsValid_OptionalSectionsCanBeEmpty()
        => Assert.Empty(DocumentationFormValidator.Validate(TestForms.Valid()));

    [Fact]
    public void GripperRowWithoutSelection_IsRejected()
    {
        var form = TestForms.Valid();
        form.Grippers.Add(new FormItem());   // wiersz dodany i niewypełniony

        var errors = DocumentationFormValidator.Validate(form);

        Assert.Single(errors);
        Assert.Equal("Grippers[0]", errors[0].Field);
    }

    [Fact]
    public void NoteLongerThanLimit_IsRejected_ButLimitItselfIsFine()
    {
        var form = TestForms.Valid();
        form.Mold.Note = new string('x', DocumentationFormValidator.MaxNoteLength);
        Assert.Empty(DocumentationFormValidator.Validate(form));

        form.Mold.Note = new string('x', DocumentationFormValidator.MaxNoteLength + 1);
        var errors = DocumentationFormValidator.Validate(form);
        Assert.Contains(errors, e => e.Field == "Mold.Note");
    }

    [Fact]
    public void TooManyItemsInList_IsRejected()
    {
        var form = TestForms.Valid();
        for (var i = 0; i <= DocumentationFormValidator.MaxItemsPerList; i++)
            form.Peripherals.Add(TestForms.Gripper(i.ToString(), $"peryferia {i}"));

        var errors = DocumentationFormValidator.Validate(form);

        Assert.Contains(errors, e => e.Field == "Peripherals");
    }

    // ---------- model formularza ----------

    [Fact]
    public void SetInjector_FillsInjectorAndRobot()
    {
        var form = new DocumentationForm();
        form.SetInjector(new InjectorOption(3, 3, "STK 900", "Wittmann W843PRO-0921"));

        Assert.Equal("3", form.Injector.Key);
        Assert.Equal("3 · STK 900", form.Injector.Label);
        Assert.Equal("Wittmann W843PRO-0921", form.Robot.Label);
    }

    [Fact]
    public void SetInjector_WithoutRobot_LeavesRobotEmpty()
    {
        var form = new DocumentationForm();
        form.SetInjector(new InjectorOption(5, 5, "STK 900", null));

        Assert.False(form.Robot.HasSelection);
    }

    [Fact]
    public void ChangingInjector_ResetsRobotSection_ButReselectingSameKeepsIt()
    {
        var form = new DocumentationForm();
        var first = new InjectorOption(3, 3, "STK 900", "Wittmann W843PRO-0921");
        form.SetInjector(first);
        form.Robot.Note = "uwaga do robota";

        form.SetInjector(first);                       // ta sama wtryskarka
        Assert.Equal("uwaga do robota", form.Robot.Note);

        form.SetInjector(new InjectorOption(4, 4, "STK 900", "HAHN PL 115 CNC/A"));   // inna
        Assert.Null(form.Robot.Note);
        Assert.Equal("HAHN PL 115 CNC/A", form.Robot.Label);
    }

    [Fact]
    public void IsEmpty_TrueForNewForm_FalseAfterAnySelection()
    {
        var form = new DocumentationForm();
        form.Grippers.Add(new FormItem());             // pusty wiersz nie liczy się jako dane
        Assert.True(form.IsEmpty);

        form.SetMold(new MoldOption("200", "Pokrywka"));
        Assert.False(form.IsEmpty);
    }

    // Sam wybór "z robotem / bez robota" to już dane: autozapis ma założyć wpis roboczy.
    // Dotyczy też "bez robota" (false), które łatwo pomylić z "nic nie wybrano".
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsEmpty_FalseWhenOnlyRobotChoiceIsMade(bool answer)
    {
        var form = new DocumentationForm { WorksWithRobot = answer };

        Assert.False(form.IsEmpty);
    }

    [Fact]
    public void ChangingInjector_DoesNotResetRobotChoice()
    {
        var form = new DocumentationForm();
        form.SetInjector(new InjectorOption(3, 3, "STK 900", "Wittmann W843PRO-0921"));
        form.WorksWithRobot = false;

        form.SetInjector(new InjectorOption(4, 4, "STK 900", "HAHN PL 115 CNC/A"));

        Assert.False(form.WorksWithRobot);   // to odpowiedź użytkownika, nie dana ze słownika
    }
}
