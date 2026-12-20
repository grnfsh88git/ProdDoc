using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services.Photos;

/// <summary>
/// Zdjęcia z punktu widzenia formularza: dodaj, zastąp, usuń. Komponent UI woła tylko to,
/// a o dysku i obrazach nic nie wie.
/// </summary>
public interface IFormPhotoService
{
    int MaxUploadBytes { get; }

    /// <summary>
    /// Zapisuje zdjęcie i przypina do pozycji. Zastępuje poprzednie (stary plik kasowany od razu).
    /// Przy błędzie pozycja zostaje bez zmian, ze starym zdjęciem.
    /// </summary>
    Task<ServiceResult<StoredPhoto>> AttachAsync(FormItem item, Stream upload, CancellationToken ct = default);

    /// <summary>Odpina zdjęcie od pozycji i kasuje plik.</summary>
    void Remove(FormItem item);

    /// <summary>
    /// Po wczytaniu wpisu roboczego: zeruje odwołania do zdjęć, których pliku już nie ma
    /// (np. skasowany przy zastąpieniu tuż przed zerwaniem połączenia). Zwraca liczbę wyczyszczonych.
    /// </summary>
    int ClearMissingPhotos(DocumentationForm form);
}
