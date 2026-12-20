using Microsoft.Extensions.Options;
using SkiaSharp;

namespace ProdDoc.Web.Services.Photos;

/// <summary>
/// Przetwarzanie zdjęć przez SkiaSharp: obrót zgodnie z EXIF, zmniejszenie, zapis jako JPEG.
/// Obiekty Skii trzymają pamięć natywną, której GC nie widzi: wszędzie "using".
/// Napisane pod SkiaSharp 3.x.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    // Ochrona przed "bombą dekompresyjną": mały plik, który po rozpakowaniu zajmuje gigabajty.
    private const long MaxSourcePixels = 100_000_000;

    private readonly PhotoOptions _options;
    private readonly ILogger<SkiaImageProcessor> _logger;

    public SkiaImageProcessor(IOptions<PhotoOptions> options, ILogger<SkiaImageProcessor> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public ServiceResult<byte[]> ToJpeg(byte[] input)
    {
        try
        {
            using var data = SKData.CreateCopy(input);
            using var codec = SKCodec.Create(data);
            if (codec is null)
                return ServiceResult<byte[]>.Fail("Ten plik nie wygląda na zdjęcie. Zrób zdjęcie aparatem albo wybierz inny plik.");

            if ((long)codec.Info.Width * codec.Info.Height > MaxSourcePixels)
                return ServiceResult<byte[]>.Fail("Zdjęcie ma zbyt dużą rozdzielczość. Zrób je ponownie w niższej jakości.");

            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null)
                return ServiceResult<byte[]>.Fail("Nie udało się odczytać zdjęcia. Spróbuj zrobić je ponownie.");

            using var oriented = Orient(decoded, codec.EncodedOrigin);
            using var scaled = ScaleDownOrNull(oriented);   // null = zdjęcie już jest dość małe
            using var image = SKImage.FromBitmap(scaled ?? oriented);
            using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, _options.JpegQuality);

            return jpeg is null
                ? ServiceResult<byte[]>.Fail("Nie udało się zapisać zdjęcia jako JPEG.")
                : ServiceResult<byte[]>.Ok(jpeg.ToArray());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Błąd przetwarzania zdjęcia ({Bytes} bajtów)", input.Length);
            return ServiceResult<byte[]>.Fail("Nie udało się przetworzyć zdjęcia. Spróbuj zrobić je ponownie.");
        }
    }

    /// <summary>
    /// Obraca/odbija bitmapę według znacznika EXIF (EncodedOrigin). Telefon zapisuje piksele zawsze tak
    /// samo, a orientację dopisuje jako znacznik. Każdy z 8 przypadków to jedna macierz przekształcenia:
    /// x' = a*x + b*y + tx, y' = c*x + d*y + ty. Dla 5-8 szerokość z wysokością zamieniają się miejscami.
    /// Tło wypełniamy na biało (przezroczysty PNG po zapisie do JPEG inaczej wyszedłby czarny).
    /// </summary>
    private static SKBitmap Orient(SKBitmap src, SKEncodedOrigin origin)
    {
        float w = src.Width, h = src.Height;

        var (outW, outH, matrix) = origin switch
        {
            SKEncodedOrigin.TopRight    => (src.Width,  src.Height, new SKMatrix(-1,  0, w,   0,  1, 0, 0, 0, 1)), // odbicie poziome
            SKEncodedOrigin.BottomRight => (src.Width,  src.Height, new SKMatrix(-1,  0, w,   0, -1, h, 0, 0, 1)), // obrót 180°
            SKEncodedOrigin.BottomLeft  => (src.Width,  src.Height, new SKMatrix( 1,  0, 0,   0, -1, h, 0, 0, 1)), // odbicie pionowe
            SKEncodedOrigin.LeftTop     => (src.Height, src.Width,  new SKMatrix( 0,  1, 0,   1,  0, 0, 0, 0, 1)), // transpozycja
            SKEncodedOrigin.RightTop    => (src.Height, src.Width,  new SKMatrix( 0, -1, h,   1,  0, 0, 0, 0, 1)), // obrót 90° w prawo (typowy pion z Androida)
            SKEncodedOrigin.RightBottom => (src.Height, src.Width,  new SKMatrix( 0, -1, h,  -1,  0, w, 0, 0, 1)),
            SKEncodedOrigin.LeftBottom  => (src.Height, src.Width,  new SKMatrix( 0,  1, 0,  -1,  0, w, 0, 0, 1)), // obrót 90° w lewo
            _                           => (src.Width,  src.Height, new SKMatrix( 1,  0, 0,   0,  1, 0, 0, 0, 1))  // TopLeft: bez zmian
        };

        var result = new SKBitmap(new SKImageInfo(outW, outH));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.White);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(src, 0, 0);
        return result;
    }

    /// <summary>Zmniejsza do MaxLongEdgePx na dłuższym boku. Zwraca null, gdy zmniejszanie niepotrzebne (nie powiększamy).</summary>
    private SKBitmap? ScaleDownOrNull(SKBitmap src)
    {
        var longEdge = Math.Max(src.Width, src.Height);
        if (longEdge <= _options.MaxLongEdgePx) return null;

        var scale = (double)_options.MaxLongEdgePx / longEdge;
        var width = Math.Max(1, (int)Math.Round(src.Width * scale));
        var height = Math.Max(1, (int)Math.Round(src.Height * scale));

        return src.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
               ?? throw new InvalidOperationException("Skia nie zmniejszyła obrazu.");
    }
}
