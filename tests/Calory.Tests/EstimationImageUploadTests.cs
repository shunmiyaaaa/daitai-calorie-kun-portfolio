using Calory.Services;
using Microsoft.AspNetCore.Http;

namespace Calory.Tests;

public class EstimationImageUploadTests
{
    [Fact]
    public void DetectMediaType_RecognizesSupportedImages()
    {
        Assert.Equal("image/jpeg", EstimationImageUpload.DetectMediaType([0xff, 0xd8, 0xff, 0xe0]));
        Assert.Equal("image/png", EstimationImageUpload.DetectMediaType([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]));
        Assert.Equal("image/webp", EstimationImageUpload.DetectMediaType("RIFF0000WEBP"u8));
    }

    [Fact]
    public void DetectMediaType_RejectsUnknownContent()
    {
        Assert.Null(EstimationImageUpload.DetectMediaType("not-an-image"u8));
    }

    [Fact]
    public async Task ReadAsync_RejectsContentTypeThatDoesNotMatchTheFile()
    {
        var bytes = new byte[] { 0xff, 0xd8, 0xff, 0xe0 };
        await using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, bytes.Length, "MealImage", "meal.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => EstimationImageUpload.ReadAsync(file, CancellationToken.None));

        Assert.Contains("形式", error.Message);
    }
}
