using System.Net;
using System.Text;
using System.Text.Json;
using Calory.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Calory.Tests;

public class CalorieEstimationImageTests
{
    [Fact]
    public async Task EstimateAsync_SendsImageWithHighDetail()
    {
        var responseJson = """
            {"output":[{"content":[{"type":"output_text","text":"{\"classification\":\"Food\",\"foods\":[{\"name\":\"ご飯\",\"amount\":\"1膳\",\"calories\":250,\"protein\":4,\"fat\":1,\"carbohydrates\":55}],\"exercises\":[]}"}]}]}
            """;
        var handler = new CaptureHandler(responseJson);
        var service = new CalorieEstimationService(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.openai.com/v1/") },
            Options.Create(new OpenAiOptions { ApiKey = "test-key", Model = "gpt-5.6-luna" }),
            NullLogger<CalorieEstimationService>.Instance);

        var result = await service.EstimateAsync("ご飯です", new EstimationImage([0xff, 0xd8, 0xff], "image/jpeg"), null, CancellationToken.None);

        Assert.Single(result.Foods);
        Assert.Contains("\"type\":\"input_image\"", handler.RequestBody);
        Assert.Contains("\"detail\":\"high\"", handler.RequestBody);
        Assert.Contains("data:image/jpeg;base64,/9j/", handler.RequestBody);
        Assert.Contains("\"store\":false", handler.RequestBody);
        using var requestJson = JsonDocument.Parse(handler.RequestBody);
        var systemPrompt = requestJson.RootElement.GetProperty("input")[0].GetProperty("content").GetString();
        Assert.Contains("合計・総計・小計などの集計行を含めない", systemPrompt);
    }

    [Fact]
    public async Task EstimateAsync_RemovesAggregateFoodRowFromApiResponse()
    {
        var responseJson = """
            {"output":[{"content":[{"type":"output_text","text":"{\"classification\":\"Food\",\"foods\":[{\"name\":\"白米\",\"amount\":\"180g\",\"calories\":280,\"protein\":4.5,\"fat\":0.5,\"carbohydrates\":64},{\"name\":\"納豆\",\"amount\":\"1パック\",\"calories\":90,\"protein\":7.4,\"fat\":4.5,\"carbohydrates\":5.4},{\"name\":\"食事の合計\",\"amount\":\"全体\",\"calories\":370,\"protein\":11.9,\"fat\":5,\"carbohydrates\":69.4}],\"exercises\":[]}"}]}]}
            """;
        var service = new CalorieEstimationService(
            new HttpClient(new CaptureHandler(responseJson)) { BaseAddress = new Uri("https://api.openai.com/v1/") },
            Options.Create(new OpenAiOptions { ApiKey = "test-key", Model = "gpt-5.6-luna" }),
            NullLogger<CalorieEstimationService>.Instance);

        var result = await service.EstimateAsync("白米180g、納豆1パック", null, CancellationToken.None);

        Assert.Equal(2, result.Foods.Count);
        Assert.Equal(370, result.TotalCalories);
        Assert.Equal(11.9m, result.TotalProtein);
    }

    sealed class CaptureHandler(string responseJson) : HttpMessageHandler
    {
        public string RequestBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        }
    }
}
