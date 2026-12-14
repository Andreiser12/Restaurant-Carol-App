using System.Buffers.Binary;
using System.Security.Cryptography;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using RestaurantCarol.Domain.Exceptions;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>What <see cref="ImageSanitizer"/> found and removed from an image.</summary>
public sealed record ImageSanitizeReport(
    int Width,
    int Height,
    long OriginalBytes,
    long CleanBytes,
    long TrailingBytesRemoved,
    bool MetadataRemoved)
{
    /// <summary>The image contained data outside the pixels (possibly hidden content).</summary>
    public bool Suspicious => TrailingBytesRemoved > 0 || MetadataRemoved;
}

/// <summary>
/// Protection against steganography (data hidden in an apparently innocent image).
///
/// An uploaded image is NOT saved as received. It is decoded to pixels and rebuilt
/// ("Content Disarm and Reconstruction"), which removes the three usual hiding places:
///  1. data appended AFTER the end of the image (e.g. a .zip archive or a script after the IEND/EOI marker);
///  2. metadata (EXIF, XMP, IPTC, comments, ICC profiles) - they can contain any text;
///  3. the least significant bit (LSB) of every colour channel - the classic way of
///     hiding a message in pixels: these bits are replaced with random values.
///     The colour difference is at most 1 in 255, so it is invisible, but the message is destroyed.
/// In addition, images with huge dimensions are rejected ("decompression bomb" protection).
/// </summary>
public static class ImageSanitizer
{
    /// <summary>The maximum accepted width / height, in pixels.</summary>
    public const int MaxDimension = 6000;

    /// <summary>
    /// Only the decoders of the allowed formats (JPEG, PNG, WebP). ImageSharp knows other formats too
    /// (TIFF, BMP, GIF...), and the known vulnerabilities of ImageSharp 3.1 are in the TIFF decoder and encoders:
    /// with this configuration a file in any other format is rejected before a decoder reads it.
    /// </summary>
    private static readonly Configuration AllowedFormats = new(
        new JpegConfigurationModule(),
        new PngConfigurationModule(),
        new WebpConfigurationModule());

    public static async Task<ImageSanitizeReport> SanitizeAsync(byte[] original, string extension, Stream output)
    {
        long trailing = CountTrailingBytes(original, extension);

        var info = TryIdentify(original);
        if (info.Width > MaxDimension || info.Height > MaxDimension)
            throw new ValidationBadRequestException(
                $"The image has {info.Width}x{info.Height} pixels. The maximum size is {MaxDimension}x{MaxDimension}.");

        // the metadata is only looked at (to report it), never used: the new image is built from the pixels alone
        bool hadMetadata = info.Metadata.ExifProfile is not null
                           || info.Metadata.XmpProfile is not null
                           || info.Metadata.IptcProfile is not null
                           || info.Metadata.IccProfile is not null
                           || info.Metadata.GetPngMetadata().TextData.Count > 0;

        using var image = Load(original);

        RandomizeLeastSignificantBits(image);

        var start = output.CanSeek ? output.Position : 0;
        await image.SaveAsync(output, CreateEncoder(extension));
        long cleanBytes = output.CanSeek ? output.Position - start : 0;

        return new ImageSanitizeReport(image.Width, image.Height, original.Length, cleanBytes, trailing, hadMetadata);
    }

    /// <summary>
    /// How many bytes are after the "official" end of the image. A normal file has 0;
    /// anything else means data attached at the end, which image viewers ignore.
    /// </summary>
    public static long CountTrailingBytes(byte[] data, string extension)
    {
        long end = extension switch
        {
            // PNG: the last chunk is IEND (4 length bytes + "IEND" + 4 CRC bytes)
            ".png" => LastIndexOf(data, "IEND"u8) is var i and >= 0 ? i + 4 + 4 : data.Length,
            // JPEG: ends with the EOI marker (FF D9)
            ".jpg" or ".jpeg" => LastIndexOf(data, new byte[] { 0xFF, 0xD9 }) is var j and >= 0 ? j + 2 : data.Length,
            // WebP: the RIFF header contains the exact file length (bytes 4-7) + 8
            ".webp" => data.Length >= 12 ? (long)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4, 4)) + 8 : data.Length,
            _ => data.Length
        };
        return Math.Max(0, data.Length - end);
    }

    private static ImageInfo TryIdentify(byte[] data)
    {
        try
        {
            return Image.Identify(new DecoderOptions { Configuration = AllowedFormats }, data);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            throw new ValidationBadRequestException("The image is damaged or cannot be read.");
        }
    }

    private static Image<Rgba32> Load(byte[] data)
    {
        try
        {
            // only the first frame: an animated image cannot hide data in the following frames;
            // SkipMetadata: the decoder reads only the pixels (EXIF, XMP, ICC profiles... are not parsed)
            return Image.Load<Rgba32>(new DecoderOptions { Configuration = AllowedFormats, MaxFrames = 1, SkipMetadata = true }, data);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            throw new ValidationBadRequestException("The image is damaged or cannot be read.");
        }
    }

    private static void RandomizeLeastSignificantBits(Image<Rgba32> image)
    {
        image.ProcessPixelRows(accessor =>
        {
            var noise = new byte[accessor.Width];
            for (int y = 0; y < accessor.Height; y++)
            {
                RandomNumberGenerator.Fill(noise);
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                {
                    ref var pixel = ref row[x];
                    byte bits = noise[x];
                    pixel.R = (byte)((pixel.R & 0xFE) | (bits & 1));
                    pixel.G = (byte)((pixel.G & 0xFE) | ((bits >> 1) & 1));
                    pixel.B = (byte)((pixel.B & 0xFE) | ((bits >> 2) & 1));
                }
            }
        });
    }

    // SkipMetadata: the new file contains only the pixels, without EXIF / XMP / IPTC / comments.
    private static IImageEncoder CreateEncoder(string extension) => extension switch
    {
        ".png" => new PngEncoder { SkipMetadata = true },
        ".jpg" or ".jpeg" => new JpegEncoder { Quality = 90, SkipMetadata = true },
        ".webp" => new WebpEncoder { Quality = 90, FileFormat = WebpFileFormatType.Lossy, SkipMetadata = true },
        _ => throw new ValidationBadRequestException("Image format not allowed.")
    };

    private static int LastIndexOf(byte[] data, ReadOnlySpan<byte> pattern) => data.AsSpan().LastIndexOf(pattern);
}
