namespace ProdDoc.Web.Services.Photos;

/// <summary>Zamienia zdjęcie z telefonu (JPEG, PNG, HEIC itp.) na mały, prosto obrócony JPEG.</summary>
public interface IImageProcessor
{
    /// <summary>Czysta operacja na pamięci, bez dysku. Zwraca JPEG albo czytelny komunikat błędu.</summary>
    ServiceResult<byte[]> ToJpeg(byte[] input);
}
