using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Tests.Services;

/// <summary>Zapis zdjęć na prawdziwym dysku (folder tymczasowy, sprzątany po teście). Przetwarzanie obrazu podstawione.</summary>
public class FilePhotoStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "proddoc-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeImageProcessor _processor = new();
    private readonly MutableTimeProvider _time = new();   // domyślnie 2026-12-18

    private FilePhotoStorage CreateStorage(int maxBytes = 1024, string? root = null) => new(
        Options.Create(new PhotoOptions { RootPath = root ?? _root, MaxUploadBytes = maxBytes }),
        _processor, _time, NullLogger<FilePhotoStorage>.Instance);

    private static MemoryStream Bytes(int count) => new(new byte[count]);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Save_WritesFileUnderMonthFolder_WithoutLeavingTempFiles()
    {
        var result = await CreateStorage().SaveAsync(Bytes(100));

        Assert.True(result.Success);
        var photo = result.Value!;
        Assert.StartsWith("2026-12/", photo.FileName);
        Assert.EndsWith(".jpg", photo.FileName);
        Assert.Equal(100, photo.SizeBytes);
        Assert.True(File.Exists(Path.Combine(_root, photo.FileName)));
        Assert.Empty(Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Save_TooLargeUpload_FailsAndWritesNothing()
    {
        var result = await CreateStorage(maxBytes: 10).SaveAsync(Bytes(11));

        Assert.False(result.Success);
        Assert.Contains("za duże", result.ErrorMessage);
        Assert.True(!Directory.Exists(_root) || Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length == 0);
    }

    [Fact]
    public async Task Save_WhenImageProcessingFails_ReturnsError_AndWritesNothing()
    {
        _processor.Fail = true;

        var result = await CreateStorage().SaveAsync(Bytes(100));

        Assert.False(result.Success);
        Assert.True(!Directory.Exists(_root) || Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length == 0);
    }

    [Fact]
    public async Task Save_WhenFolderCannotBeCreated_ReturnsFriendlyError_InsteadOfThrowing()
    {
        // Pod folderem głównym leży PLIK o nazwie "blocker", więc nie da się tam utworzyć podfolderu.
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "blocker"), "x");
        var storage = CreateStorage(root: Path.Combine(_root, "blocker", "sub"));

        var result = await storage.SaveAsync(Bytes(100));

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Delete_RemovesFile_AndIgnoresMissingOrEmptyNames()
    {
        var storage = CreateStorage();
        var name = (await storage.SaveAsync(Bytes(100))).Value!.FileName;

        Assert.True(storage.Exists(name));
        Assert.True(storage.Delete(name));
        Assert.False(storage.Exists(name));
        Assert.False(storage.Delete(name));    // już go nie ma
        Assert.False(storage.Delete(null));
    }

    [Fact]
    public async Task Delete_RefusesPathsOutsideRoot()
    {
        var storage = CreateStorage();
        await storage.SaveAsync(Bytes(10));    // tworzy folder główny

        var outsideName = $"outside-{Guid.NewGuid():N}.txt";
        var outsidePath = Path.Combine(Path.GetTempPath(), outsideName);   // folder NAD folderem głównym
        File.WriteAllText(outsidePath, "nie ruszać");
        try
        {
            Assert.False(storage.Delete("../" + outsideName));
            Assert.False(storage.Delete(outsidePath));          // ścieżka bezwzględna
            Assert.True(File.Exists(outsidePath));
        }
        finally
        {
            File.Delete(outsidePath);
        }
    }
}
