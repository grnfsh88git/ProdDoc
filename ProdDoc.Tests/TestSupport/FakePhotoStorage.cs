using ProdDoc.Web.Services;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Tests.TestSupport;

/// <summary>Magazyn zdjęć w pamięci: zamiast dysku zbiór nazw plików.</summary>
public sealed class FakePhotoStorage : IPhotoStorage
{
    private int _counter;

    public HashSet<string> Files { get; } = new();
    public bool FailNextSave { get; set; }
    public int MaxUploadBytes => 1024;

    public Task<ServiceResult<StoredPhoto>> SaveAsync(Stream upload, CancellationToken ct = default)
    {
        if (FailNextSave)
            return Task.FromResult(ServiceResult<StoredPhoto>.Fail("Nie udało się zapisać zdjęcia."));

        var name = $"2026-12/photo{++_counter}.jpg";
        Files.Add(name);
        return Task.FromResult(ServiceResult<StoredPhoto>.Ok(new StoredPhoto(name, 123)));
    }

    public bool Delete(string? fileName) => fileName is not null && Files.Remove(fileName);
    public bool Exists(string? fileName) => fileName is not null && Files.Contains(fileName);
}
