namespace ProdDoc.Web.Services.Photos;

/// <summary>Zdjęcie zapisane na dysku: nazwa względem folderu głównego (ze '/') i rozmiar po zmniejszeniu.</summary>
public sealed record StoredPhoto(string FileName, int SizeBytes);

/// <summary>Fizyczny zapis zdjęć. Jedyne miejsce w aplikacji, które dotyka dysku ze zdjęciami.</summary>
public interface IPhotoStorage
{
    /// <summary>
    /// Limit rozmiaru wysyłanego pliku. UI otwiera strumień z limitem MaxUploadBytes + 1,
    /// żeby nadmiar wykrył serwis i podał czytelny komunikat, a nie wyjątek przeglądarki.
    /// </summary>
    int MaxUploadBytes { get; }

    /// <summary>Przetwarza (zmniejsza, obraca) i zapisuje zdjęcie. Błąd = komunikat, na dysku nic nie zostaje.</summary>
    Task<ServiceResult<StoredPhoto>> SaveAsync(Stream upload, CancellationToken ct = default);

    /// <summary>Kasuje plik. Zwraca false, gdy pliku nie było, nazwa jest podejrzana albo kasowanie się nie udało. Nie rzuca wyjątków.</summary>
    bool Delete(string? fileName);

    bool Exists(string? fileName);
}
