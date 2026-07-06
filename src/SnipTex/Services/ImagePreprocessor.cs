using System.Windows.Media;
using System.IO;
using System.Windows.Media.Imaging;
using SnipTex.Domain;

namespace SnipTex.Services;

public static class ImagePreprocessor
{
    public static PreparedImage Prepare(BitmapSource source, int maxEdge)
    {
        if (maxEdge < 256) throw new ArgumentOutOfRangeException(nameof(maxEdge));

        BitmapSource processed = source;
        var longest = Math.Max(source.PixelWidth, source.PixelHeight);
        if (longest > maxEdge)
        {
            var scale = maxEdge / (double)longest;
            var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            transformed.Freeze();
            processed = transformed;
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(processed));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return new PreparedImage(stream.ToArray(), processed.PixelWidth, processed.PixelHeight);
    }
}
