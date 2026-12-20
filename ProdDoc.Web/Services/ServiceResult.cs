namespace ProdDoc.Web.Services;

/// <summary>
/// Wynik operacji serwisu: albo dane, albo czytelny komunikat dla użytkownika.
/// Serwisy NIE rzucają wyjątków na UI. Szczegóły błędu trafiają do logu,
/// a komponent pokazuje tylko ErrorMessage.
/// </summary>
public sealed class ServiceResult<T>
{
    private ServiceResult(bool success, T? value, string? errorMessage)
    {
        Success = success;
        Value = value;
        ErrorMessage = errorMessage;
    }

    public bool Success { get; }
    public T? Value { get; }
    public string? ErrorMessage { get; }

    public static ServiceResult<T> Ok(T value) => new(true, value, null);
    public static ServiceResult<T> Fail(string message) => new(false, default, message);
}
