namespace VoltechStore.Api.Extensions;

internal static class UploadImageFormat
{
    public static async Task<string?> DetectAsync(Stream image, CancellationToken ct)
    {
        var header = new byte[12];
        var count = await image.ReadAtLeastAsync(header, header.Length, false, ct);
        image.Position = 0;
        return GetExtension(header.AsSpan(0, count));
    }

    private static string? GetExtension(ReadOnlySpan<byte> header)
    {
        ReadOnlySpan<byte> jpeg = [0xff, 0xd8, 0xff];
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
        if (header.StartsWith(jpeg))
            return "jpg";
        if (header.StartsWith(png))
            return "png";
        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
            return "webp";

        return null;
    }
}
