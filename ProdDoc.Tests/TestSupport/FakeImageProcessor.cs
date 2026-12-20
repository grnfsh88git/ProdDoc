using ProdDoc.Web.Services;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Tests.TestSupport;

/// <summary>Udaje przetwarzanie obrazu: oddaje bajty bez zmian albo zwraca błąd.</summary>
public sealed class FakeImageProcessor : IImageProcessor
{
    public bool Fail { get; set; }

    public ServiceResult<byte[]> ToJpeg(byte[] input) => Fail
        ? ServiceResult<byte[]>.Fail("Nie udało się przetworzyć zdjęcia.")
        : ServiceResult<byte[]>.Ok(input);
}
