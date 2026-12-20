namespace ProdDoc.Web.Models;

/// <summary>Słownik peryferiów (tabela w bazie ProdDoc, edytowana ręcznie w SQL).</summary>
public class Peripheral
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
