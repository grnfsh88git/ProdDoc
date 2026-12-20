using System.Globalization;

namespace ProdDoc.Web.Models.Forms;

/// <summary>
/// Cały formularz jednego wpisu w pamięci. Komponenty Razor wiążą się z tą klasą.
/// Zero dostępu do bazy: zapisem zajmuje się IDocumentationService.
/// </summary>
public class DocumentationForm
{
    public FormItem Injector { get; set; } = new();

    /// <summary>Robot wynika z wtryskarki (nie wybieramy go ręcznie). Pusta Label = wtryskarka bez robota.</summary>
    public FormItem Robot { get; set; } = new();

    public FormItem Mold { get; set; } = new();

    /// <summary>
    /// Praca z robotem: true = z robotem, false = bez robota, null = nie wybrano (stan początkowy).
    /// To odpowiedź użytkownika, więc zmiana wtryskarki jej nie zeruje (inaczej niż robot, który wynika ze słownika).
    /// </summary>
    public bool? WorksWithRobot { get; set; }

    /// <summary>Zarezerwowane na przyszłą rozbudowę: na razie tylko zdjęcie, bez uwag i bez wyboru.</summary>
    public FormItem InjectorParameters { get; set; } = new();

    public List<FormItem> Grippers { get; set; } = new();
    public List<FormItem> Peripherals { get; set; } = new();

    /// <summary>
    /// Wybór wtryskarki. Ustawia też robota z danych wtryskarki.
    /// Ta sama wtryskarka wybrana ponownie niczego nie zmienia (nie kasujemy uwag robota).
    /// Inna wtryskarka = robot od nowa: stare uwagi i zdjęcie dotyczyły poprzedniego robota.
    /// </summary>
    public void SetInjector(InjectorOption? option)
    {
        var newKey = option?.Id.ToString(CultureInfo.InvariantCulture);
        if (newKey == Injector.Key) return;

        var label = option is null ? null
                  : option.Nr is null ? option.Name
                  : $"{option.Nr} · {option.Name}";
        Injector.Select(newKey, label);
        Robot = new FormItem { Label = option?.Robot };
    }

    public void SetMold(MoldOption? option) => Mold.Select(option?.Number, option?.Label);

    /// <summary>Prawda, gdy nic nie wpisano. UI używa tego, żeby nie tworzyć pustych wpisów roboczych w bazie.</summary>
    public bool IsEmpty =>
        Injector.IsEmpty && Robot.IsEmpty && Mold.IsEmpty && InjectorParameters.IsEmpty
        && WorksWithRobot is null
        && Grippers.All(g => g.IsEmpty) && Peripherals.All(p => p.IsEmpty);
}
