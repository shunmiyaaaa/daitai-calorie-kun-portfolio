using Microsoft.AspNetCore.Http;

namespace Calory.Services;

public sealed record EstimationImage(byte[] Bytes, string MediaType);

public static class EstimationImageUpload
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxRequestBytes = 6 * 1024 * 1024;

    public static async Task<EstimationImage> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length <= 0)
            throw new InvalidOperationException("画像ファイルが空です。");
        if (file.Length > MaxFileBytes)
            throw new InvalidOperationException("画像は5MB以下にしてください。");

        var declaredMediaType = NormalizeMediaType(file.ContentType);
        if (declaredMediaType is null)
            throw new InvalidOperationException("JPEG、PNG、WEBP形式の画像を選択してください。");

        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await input.CopyToAsync(buffer, ct);
        if (buffer.Length > MaxFileBytes)
            throw new InvalidOperationException("画像は5MB以下にしてください。");

        var bytes = buffer.ToArray();
        var detectedMediaType = DetectMediaType(bytes);
        if (detectedMediaType is null || detectedMediaType != declaredMediaType)
            throw new InvalidOperationException("画像ファイルの形式を確認できませんでした。JPEG、PNG、WEBP形式を使用してください。");

        return new EstimationImage(bytes, detectedMediaType);
    }

    public static string? DetectMediaType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
            return "image/jpeg";

        ReadOnlySpan<byte> pngSignature = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
        if (bytes.Length >= pngSignature.Length && bytes[..pngSignature.Length].SequenceEqual(pngSignature))
            return "image/png";

        if (bytes.Length >= 12 &&
            bytes[..4].SequenceEqual("RIFF"u8) &&
            bytes.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }

    static string? NormalizeMediaType(string? mediaType) => mediaType?.ToLowerInvariant() switch
    {
        "image/jpeg" or "image/jpg" => "image/jpeg",
        "image/png" => "image/png",
        "image/webp" => "image/webp",
        _ => null
    };
}
