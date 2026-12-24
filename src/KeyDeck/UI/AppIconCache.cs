using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Platform;

namespace KeyDeck.UI;

internal sealed class AppIconCache
{
    readonly Dictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public ImageSource? Get(AppEntry entry) => GetByPath(ResolveSource(entry));

    public ImageSource? GetByPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_cache.TryGetValue(path, out ImageSource? cached))
            return cached;

        ImageSource? image = null;
        try
        {
            if (AppIconExtractor.TryExtract(path) is { } icon)
            {
                var bitmap = Bitmap.FromRgbaUnpremultiplied(icon.Rgba, new PixelSize(icon.Width, icon.Height));
                image = ImageSource.FromBitmap(bitmap);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            image = null;
        }

        _cache[path] = image;
        return image;
    }

    static string ResolveSource(AppEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.IconLocation) && File.Exists(entry.IconLocation))
            return entry.IconLocation;
        if (!string.IsNullOrEmpty(entry.TargetPath) && File.Exists(entry.TargetPath))
            return entry.TargetPath;
        return entry.SourcePath;
    }
}
