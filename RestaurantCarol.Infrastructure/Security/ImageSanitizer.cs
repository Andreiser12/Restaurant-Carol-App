using System.Buffers.Binary;
using System.Security.Cryptography;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace RestaurantCarol.Infrastructure.Security;

/// <summary>Ce a gasit si a eliminat <see cref="ImageSanitizer"/> dintr-o imagine.</summary>
public sealed record ImageSanitizeReport(
    int Width,
    int Height,
    long OriginalBytes,
    long CleanBytes,
    long TrailingBytesRemoved,
    bool MetadataRemoved)
{
    /// <summary>Imaginea continea date in afara pixelilor (posibil continut ascuns).</summary>
    public bool Suspicious => TrailingBytesRemoved > 0 || MetadataRemoved;
}

/// <summary>
/// Protectie impotriva steganografiei (date ascunse intr-o imagine aparent nevinovata).
///
/// O imagine incarcata NU se salveaza asa cum a venit. Este decodata in pixeli si reconstruita
/// ("Content Disarm and Reconstruction"), ceea ce elimina cele trei locuri obisnuite de ascundere:
///  1. date lipite DUPA sfarsitul imaginii (ex: o arhiva .zip sau un script dupa marcajul IEND/EOI);
///  2. metadate (EXIF, XMP, IPTC, comentarii, profile ICC) - pot contine orice text;
///  3. bitul cel mai putin semnificativ (LSB) al fiecarui canal de culoare - metoda clasica de
///     ascundere a unui mesaj in pixeli: acesti biti sunt inlocuiti cu valori aleatoare.
///     Diferenta de culoare este de cel mult 1 din 255, deci invizibila, dar mesajul este distrus.
/// In plus, imaginile cu dimensiuni uriase sunt respinse (protectie "decompression bomb").
/// </summary>
public static class ImageSanitizer
{
    /// <summary>Latimea / inaltimea maxima acceptata, in pixeli.</summary>
    public const int MaxDimension = 6000;

    public static async Task<ImageSanitizeReport> SanitizeAsync(byte[] original, string extension, Stream output)
    {
        long trailing = CountTrailingBytes(original, extension);

        var info = TryIdentify(original);
        if (info.Width > MaxDimension || info.Height > MaxDimension)
            throw new ValidationBadRequestException(
                $"Imaginea are {info.Width}x{info.Height} pixeli. Dimensiunea maxima este {MaxDimension}x{MaxDimension}.");

        using var image = Load(original);

        bool hadMetadata = image.Metadata.ExifProfile is not null
                           || image.Metadata.XmpProfile is not null
                           || image.Metadata.IptcProfile is not null
                           || image.Metadata.GetPngMetadata().TextData.Count > 0;

        RandomizeLeastSignificantBits(image);

        var start = output.CanSeek ? output.Position : 0;
        await image.SaveAsync(output, CreateEncoder(extension));
        long cleanBytes = output.CanSeek ? output.Position - start : 0;

        return new ImageSanitizeReport(image.Width, image.Height, original.Length, cleanBytes, trailing, hadMetadata);
    }

    /// <summary>
    /// Cati octeti se afla dupa sfarsitul "oficial" al imaginii. Un fisier normal are 0;
    /// orice altceva inseamna date atasate la final, pe care programele de vizualizare le ignora.
    /// </summary>
    public static long CountTrailingBytes(byte[] data, string extension)
    {
        long end = extension switch
        {
            // PNG: ultimul bloc este IEND (4 octeti lungime + "IEND" + 4 octeti CRC)
            ".png" => LastIndexOf(data, "IEND"u8) is var i and >= 0 ? i + 4 + 4 : data.Length,
            // JPEG: se termina cu marcajul EOI (FF D9)
            ".jpg" or ".jpeg" => LastIndexOf(data, new byte[] { 0xFF, 0xD9 }) is var j and >= 0 ? j + 2 : data.Length,
            // WebP: antetul RIFF contine lungimea exacta a fisierului (octetii 4-7) + 8
            ".webp" => data.Length >= 12 ? (long)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4, 4)) + 8 : data.Length,
            _ => data.Length
        };
        return Math.Max(0, data.Length - end);
    }

    private static ImageInfo TryIdentify(byte[] data)
    {
        try
        {
            return Image.Identify(data);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            throw new ValidationBadRequestException("Imaginea este deteriorata sau nu poate fi citita.");
        }
    }

    private static Image<Rgba32> Load(byte[] data)
    {
        try
        {
            // doar primul cadru: o imagine animata nu poate ascunde date in cadrele urmatoare
            return Image.Load<Rgba32>(new DecoderOptions { MaxFrames = 1 }, data);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            throw new ValidationBadRequestException("Imaginea este deteriorata sau nu poate fi citita.");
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

    // SkipMetadata: fisierul nou contine doar pixelii, fara EXIF / XMP / IPTC / comentarii.
    private static IImageEncoder CreateEncoder(string extension) => extension switch
    {
        ".png" => new PngEncoder { SkipMetadata = true },
        ".jpg" or ".jpeg" => new JpegEncoder { Quality = 90, SkipMetadata = true },
        ".webp" => new WebpEncoder { Quality = 90, FileFormat = WebpFileFormatType.Lossy, SkipMetadata = true },
        _ => throw new ValidationBadRequestException("Format de imagine nepermis.")
    };

    private static int LastIndexOf(byte[] data, ReadOnlySpan<byte> pattern) => data.AsSpan().LastIndexOf(pattern);
}
