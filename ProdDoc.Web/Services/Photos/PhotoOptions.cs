namespace ProdDoc.Web.Services.Photos;

/// <summary>Ustawienia zdjęć. Źródło: sekcja "Photos" w appsettings.json.</summary>
public sealed class PhotoOptions
{
    public const string SectionName = "Photos";

    /// <summary>Adres, pod którym serwer wystawia zdjęcia do podglądu.</summary>
    public const string RequestPath = "/photos";

    /// <summary>Folder główny zdjęć na serwerze. Konto puli aplikacji musi mieć w nim prawo Modify.</summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Maksymalny rozmiar zdjęcia PRZED zmniejszeniem (15 MB: aparaty 50 Mpx robią 8–15 MB).</summary>
    public int MaxUploadBytes { get; set; } = 15 * 1024 * 1024;

    /// <summary>Dłuższy bok po zmniejszeniu. Mniejsze zdjęcia nie są powiększane.</summary>
    public int MaxLongEdgePx { get; set; } = 1600;

    public int JpegQuality { get; set; } = 80;

    /// <summary>Adres zdjęcia do tagu img. Nazwa pliku zawiera tylko cyfry, litery, '-' i '/'.</summary>
    public static string UrlFor(string fileName) => $"{RequestPath}/{fileName}";
}
