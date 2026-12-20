using System.Globalization;
using Microsoft.Extensions.Options;

namespace ProdDoc.Web.Services.Photos;

/// <summary>Zapis zdjęć jako plików JPEG w folderze głównym, w podfolderach miesięcy.</summary>
public sealed class FilePhotoStorage : IPhotoStorage
{
    private readonly PhotoOptions _options;
    private readonly IImageProcessor _processor;
    private readonly TimeProvider _time;
    private readonly ILogger<FilePhotoStorage> _logger;

    public FilePhotoStorage(
        IOptions<PhotoOptions> options,
        IImageProcessor processor,
        TimeProvider time,
        ILogger<FilePhotoStorage> logger)
    {
        _options = options.Value;
        _processor = processor;
        _time = time;
        _logger = logger;
    }

    public int MaxUploadBytes => _options.MaxUploadBytes;

    public async Task<ServiceResult<StoredPhoto>> SaveAsync(Stream upload, CancellationToken ct = default)
    {
        string? tempPath = null;
        try
        {
            var bytes = await ReadWithLimitAsync(upload, ct);
            if (bytes is null)
                return ServiceResult<StoredPhoto>.Fail(
                    $"Zdjęcie jest za duże (maks. {_options.MaxUploadBytes / (1024 * 1024)} MB). Zrób je w niższej rozdzielczości.");

            // Zmniejszanie to praca procesora: poza wątkiem obsługującym połączenie z telefonem.
            var processed = await Task.Run(() => _processor.ToJpeg(bytes), ct);
            if (!processed.Success)
                return ServiceResult<StoredPhoto>.Fail(processed.ErrorMessage!);
            var jpeg = processed.Value!;

            var relative = $"{_time.GetLocalNow().ToString("yyyy-MM", CultureInfo.InvariantCulture)}/{Guid.NewGuid():N}.jpg";
            var finalPath = ResolvePath(relative)
                ?? throw new InvalidOperationException("Wygenerowana ścieżka wyszła poza folder zdjęć.");

            Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

            // Najpierw plik tymczasowy, potem zmiana nazwy: nigdy nie ma "pół zdjęcia" pod docelową nazwą.
            tempPath = finalPath + ".tmp";
            await File.WriteAllBytesAsync(tempPath, jpeg, ct);
            File.Move(tempPath, finalPath);
            tempPath = null;

            return ServiceResult<StoredPhoto>.Ok(new StoredPhoto(relative, jpeg.Length));
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            // Typowo: brak miejsca na dysku, brak uprawnień puli aplikacji, folder niedostępny.
            _logger.LogError(ex, "Nie udało się zapisać zdjęcia w {Root}", _options.RootPath);
            TryDeleteFile(tempPath);
            return ServiceResult<StoredPhoto>.Fail(
                "Nie udało się zapisać zdjęcia na serwerze. Wpis możesz zapisać bez zdjęcia. Jeśli błąd się powtarza, daj znać działowi automatyki.");
        }
    }

    public bool Delete(string? fileName)
    {
        var path = ResolvePath(fileName);
        if (path is null)
        {
            if (!string.IsNullOrWhiteSpace(fileName))
                _logger.LogWarning("Odmowa skasowania pliku spoza folderu zdjęć: {FileName}", fileName);
            return false;
        }

        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            // Nieskasowany plik to tylko zbędny plik: nie przerywamy pracy użytkownika.
            _logger.LogWarning(ex, "Nie udało się skasować zdjęcia {FileName}", fileName);
            return false;
        }
    }

    public bool Exists(string? fileName)
    {
        var path = ResolvePath(fileName);
        return path is not null && File.Exists(path);
    }

    /// <summary>Czyta strumień do pamięci, przerywając po przekroczeniu limitu. Null = za duże.</summary>
    private async Task<byte[]?> ReadWithLimitAsync(Stream upload, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await upload.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > _options.MaxUploadBytes) return null;
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    /// <summary>
    /// Zamienia nazwę względną na pełną ścieżkę, ale tylko jeśli leży WEWNĄTRZ folderu głównego.
    /// Nazwy typu "..\..\Windows\x" albo "C:\x" dają null. To zabezpieczenie przed kasowaniem cudzych plików.
    /// </summary>
    private string? ResolvePath(string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || string.IsNullOrWhiteSpace(_options.RootPath)) return null;
        try
        {
            var root = Path.GetFullPath(_options.RootPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(root, relative));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
        }
        catch (ArgumentException)
        {
            return null;   // niedozwolone znaki w nazwie
        }
    }

    private void TryDeleteFile(string? path)
    {
        if (path is null) return;
        try { File.Delete(path); }
        catch (Exception ex) { _logger.LogWarning(ex, "Nie udało się skasować pliku tymczasowego {Path}", path); }
    }
}
