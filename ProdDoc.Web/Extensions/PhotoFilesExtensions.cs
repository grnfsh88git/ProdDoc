using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Web.Extensions;

public static class PhotoFilesExtensions
{
    /// <summary>
    /// Wystawia folder zdjęć pod adresem /photos (tylko do odczytu, tylko ten folder).
    /// Gdy folderu nie da się utworzyć, aplikacja startuje dalej (formularz działa bez zdjęć)
    /// i zapisuje błąd w logu, zamiast wyłączać całość.
    /// </summary>
    public static WebApplication UsePhotoFiles(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<PhotoOptions>>().Value;
        try
        {
            var root = Path.GetFullPath(options.RootPath);
            Directory.CreateDirectory(root);

            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(root),
                RequestPath = PhotoOptions.RequestPath,
                // GUID w nazwie = zdjęcie nigdy się nie zmienia, więc telefon może je trzymać w pamięci podręcznej.
                OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "private,max-age=86400"
            });
        }
        catch (Exception ex)
        {
            app.Logger.LogError(ex, "Folder zdjęć {Root} jest niedostępny. Podgląd i zapis zdjęć nie zadziałają.", options.RootPath);
        }
        return app;
    }
}
