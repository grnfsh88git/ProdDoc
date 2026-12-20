using Microsoft.EntityFrameworkCore;
using ProdDoc.Web.Data;
using ProdDoc.Web.Services;
using ProdDoc.Web.Services.Entries;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Web.Extensions;

/// <summary>Rejestracja warstwy danych, serwisów i zdjęć w jednym miejscu, żeby Program.cs został czytelny.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddProdDocData(this IServiceCollection services, IConfiguration config)
    {
        // Brak connection stringa = aplikacja nie wstaje i mówi dlaczego (lepsze niż błąd przy pierwszym kliknięciu).
        var prodDocCs = config.GetConnectionString("ProdDoc")
            ?? throw new InvalidOperationException("Brak ConnectionStrings:ProdDoc w appsettings.json.");
        var raportyCs = config.GetConnectionString("Raporty")
            ?? throw new InvalidOperationException("Brak ConnectionStrings:Raporty w appsettings.json.");

        // Fabryki zamiast zwykłego DbContext: w Blazor Server "zakres" żyje tak długo jak połączenie telefonu
        // (często całą zmianę). Fabryka daje kontekst na jedno zapytanie, który się zamyka.
        // Ponowienia: tylko 2 próby po 2 s. Domyślne ustawienia EF potrafią czekać ok. minuty,
        // a użytkownik na hali chce komunikat po kilku sekundach.
        services.AddDbContextFactory<ProdDocDbContext>(o => o.UseSqlServer(prodDocCs, sql =>
            sql.EnableRetryOnFailure(2, TimeSpan.FromSeconds(2), null).CommandTimeout(15)));

        services.AddDbContextFactory<RaportyDbContext>(o => o.UseSqlServer(raportyCs, sql =>
            sql.EnableRetryOnFailure(2, TimeSpan.FromSeconds(2), null).CommandTimeout(15)));

        // TimeProvider pozwala w testach podstawić zegar. W aplikacji to zwykły czas serwera.
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IDictionaryService, DictionaryService>();
        services.AddScoped<IDocumentationService, DocumentationService>();

        // Przeglądanie zapisanych wpisów (tylko odczyt). Domyślne wartości są w klasie EntryBrowserOptions.
        // Opcjonalnie nadpiszesz je w appsettings.json, sekcja "EntryBrowser"
        // (np. "ThumbnailsPerEntry": 0 przełącza listę na samą liczbę zdjęć, bez przebudowy).
        var browserOptions = new EntryBrowserOptions();
        config.GetSection("EntryBrowser").Bind(browserOptions);
        services.AddSingleton(browserOptions);
        services.AddScoped<IEntryQueryService, EntryQueryService>();
        services.AddScoped<EntryBrowserState>();   // filtry i strona listy przeżywają wejście w szczegóły i powrót
        return services;
    }

    /// <summary>Rejestracja obsługi zdjęć. Błędna konfiguracja zatrzymuje start z czytelnym komunikatem.</summary>
    public static IServiceCollection AddProdDocPhotos(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<PhotoOptions>()
            .Bind(config.GetSection(PhotoOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.RootPath), "Brak Photos:RootPath w appsettings.json.")
            .Validate(o => o.MaxUploadBytes > 0 && o.MaxLongEdgePx >= 200 && o.JpegQuality is >= 1 and <= 100,
                      "Photos: niepoprawne MaxUploadBytes / MaxLongEdgePx / JpegQuality.")
            .ValidateOnStart();

        // Klasy bez stanu, więc jedna instancja na całą aplikację wystarczy.
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddSingleton<IPhotoStorage, FilePhotoStorage>();
        services.AddSingleton<IFormPhotoService, FormPhotoService>();
        return services;
    }
}
