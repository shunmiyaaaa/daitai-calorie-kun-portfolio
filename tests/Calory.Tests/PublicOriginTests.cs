using Calory.Services;
using Microsoft.AspNetCore.Http;

namespace Calory.Tests;

public class PublicOriginTests
{
    [Fact]
    public void Parse_AcceptsHttpsOrigin()
    {
        var origin = PublicOrigin.Parse("https://calory.example.test");

        Assert.Equal("https", origin.Scheme);
        Assert.Equal("calory.example.test", origin.Host);
    }

    [Theory]
    [InlineData("http://calory.example.test")]
    [InlineData("https://calory.example.test/path")]
    [InlineData("not-a-url")]
    public void Parse_RejectsInvalidPublicOrigin(string value)
    {
        Assert.Throws<InvalidOperationException>(() => PublicOrigin.Parse(value));
    }

    [Fact]
    public void Apply_ReplacesInternalRequestOrigin()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("internal.example", 5000);

        PublicOrigin.Apply(
            context.Request,
            PublicOrigin.Parse("https://calory.example.test"));

        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal("calory.example.test", context.Request.Host.Value);
    }
}
