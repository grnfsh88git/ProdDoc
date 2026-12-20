namespace ProdDoc.Web.Models;

// Lekkie obiekty do list rozwijanych. Komponenty nie widzą encji z bazy, tylko te typy.

/// <summary>Wtryskarka z listy. Robot jest już przycięty; null = wtryskarka bez robota.</summary>
public sealed record InjectorOption(int Id, int? Nr, string Name, string? Robot)
{
    /// <summary>Tekst w comboboxie: "nr · nazwa · robot". Nazwy się powtarzają (np. STK 900), więc nr i robot je rozróżniają.</summary>
    public string Label
    {
        get
        {
            var robot = Robot ?? "bez robota";
            return Nr is null ? $"{Name} · {robot}" : $"{Nr} · {Name} · {robot}";
        }
    }
}

/// <summary>Forma. Label = opis do pokazania w liście, Number = klucz zapisywany we wpisie.</summary>
public sealed record MoldOption(string Number, string Label);

public sealed record GripperOption(int Id, string Name);

public sealed record PeripheralOption(int Id, string Name);
