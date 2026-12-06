#if WINDOWS
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InfiniteCanvas.Rendering;

/// <summary>Reads one encoded image per native tile (for example, TIFF or PNG) through WPF's
/// installed codecs. The provider owns and disposes each stream returned by openTile.
/// Supply a separate descriptor for each tile in a tiled acquisition.
/// The legacy adapter converts the first decoded frame to Gray8 through WPF.</summary>
public sealed class EncodedImageTileSource(
    Func<BackgroundTileDescriptor, CancellationToken, ValueTask<Stream>> openTile, Rotation rotation = Rotation.Rotate0) : IBackgroundTileSource
{
    private readonly Func<BackgroundTileDescriptor, CancellationToken, ValueTask<Stream>> _openTile =
        openTile ?? throw new ArgumentNullException(nameof(openTile));

    public async ValueTask<BackgroundTilePayload> ResolveAsync(BackgroundTileRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Descriptor.PixelFormat != BackgroundTilePixelFormat.Gray8)
            throw new NotSupportedException("This encoded image source supports Gray8 requests.");
        var byteLength = request.GetByteLength();
        using var stream = await _openTile(request.Descriptor, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        BitmapSource image = decoder.Frames[0];
        if (rotation != Rotation.Rotate0)
        {
            var degrees = rotation switch
            {
                Rotation.Rotate90 => 90,
                Rotation.Rotate180 => 180,
                Rotation.Rotate270 => 270,
                _ => throw new ArgumentOutOfRangeException(nameof(rotation))
            };
            image = new TransformedBitmap(image, new RotateTransform(degrees));
        }
        if (image.PixelWidth != request.Descriptor.NativePixelWidth || image.PixelHeight != request.Descriptor.NativePixelHeight)
            throw new InvalidDataException("Decoded image dimensions differ from the native tile descriptor.");

        var (width, height) = request.CanonicalDimensions;
        if (image.Format != PixelFormats.Gray8)
            image = new FormatConvertedBitmap(image, PixelFormats.Gray8, null, 0);
        if (width != image.PixelWidth || height != image.PixelHeight)
            image = new TransformedBitmap(image, new ScaleTransform((double)width / image.PixelWidth, (double)height / image.PixelHeight));

        var bytes = new byte[byteLength];
        image.CopyPixels(bytes, request.RowStride, 0);
        cancellationToken.ThrowIfCancellationRequested();
        return new BackgroundTilePayload(request, bytes, ownsPixels: true);
    }
}
#endif
