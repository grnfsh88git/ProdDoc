using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProdDoc.Web.Services.Photos;
using SkiaSharp;

namespace ProdDoc.Tests.Services;

/// <summary>
/// Zmniejszanie i konwersja zdjęć na prawdziwej Skii. Obrazy generujemy w teście.
/// Obrotu według EXIF te testy NIE sprawdzają: to sprawdzasz ręcznie na telefonie (zdjęcie w pionie i w poziomie).
/// </summary>
public class SkiaImageProcessorTests
{
    private readonly SkiaImageProcessor _processor = new(
        Options.Create(new PhotoOptions { MaxLongEdgePx = 1600, JpegQuality = 80 }),
        NullLogger<SkiaImageProcessor>.Instance);

    private static byte[] Encode(int width, int height, SKColor color, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height));
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(color);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static (SKEncodedImageFormat Format, int Width, int Height) Inspect(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        return (codec.EncodedFormat, codec.Info.Width, codec.Info.Height);
    }

    [Fact]
    public void LargeLandscapePhoto_IsScaledDownToLongEdge_AsJpeg()
    {
        var result = _processor.ToJpeg(Encode(4000, 3000, SKColors.Red, SKEncodedImageFormat.Jpeg));

        Assert.True(result.Success);
        var (format, width, height) = Inspect(result.Value!);
        Assert.Equal(SKEncodedImageFormat.Jpeg, format);
        Assert.Equal(1600, width);
        Assert.Equal(1200, height);
    }

    [Fact]
    public void LargePortraitPhoto_LongEdgeIsHeight()
    {
        var result = _processor.ToJpeg(Encode(3000, 4000, SKColors.Red, SKEncodedImageFormat.Jpeg));

        var (_, width, height) = Inspect(result.Value!);
        Assert.Equal(1200, width);
        Assert.Equal(1600, height);
    }

    [Fact]
    public void SmallPhoto_IsNotUpscaled()
    {
        var result = _processor.ToJpeg(Encode(800, 600, SKColors.Red, SKEncodedImageFormat.Jpeg));

        var (_, width, height) = Inspect(result.Value!);
        Assert.Equal(800, width);
        Assert.Equal(600, height);
    }

    [Fact]
    public void TransparentPng_GetsWhiteBackground_NotBlack()
    {
        var result = _processor.ToJpeg(Encode(10, 10, SKColors.Transparent, SKEncodedImageFormat.Png));

        Assert.True(result.Success);
        using var bitmap = SKBitmap.Decode(result.Value!);
        var pixel = bitmap.GetPixel(5, 5);
        Assert.True(pixel.Red > 250 && pixel.Green > 250 && pixel.Blue > 250, $"Piksel: {pixel}");
    }

    [Fact]
    public void NotAnImage_ReturnsFriendlyError()
    {
        var result = _processor.ToJpeg(new byte[] { 1, 2, 3, 4, 5 });

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }
}
