using System.Net.Http.Headers;
using System.Net;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Calory.Services;

public sealed class OpenAiOptions { public string Model { get; set; } = "gpt-5.6-luna"; public string? ApiKey { get; set; } }
public sealed record ProfileForEstimation(int Age, string Sex, decimal HeightCm, decimal WeightKg);
public sealed class FoodEstimate { public string Name { get; set; } = ""; public string Amount { get; set; } = ""; public int Calories { get; set; } public decimal Protein { get; set; } public decimal Fat { get; set; } public decimal Carbohydrates { get; set; } }
public sealed class ExerciseEstimate { public string Name { get; set; } = ""; public int? DurationMinutes { get; set; } public decimal? DistanceKm { get; set; } public int? Sets { get; set; } public int? Repetitions { get; set; } public decimal? WeightKg { get; set; } public string? Notes { get; set; } public int CaloriesBurned { get; set; } }
public sealed class EstimationResult
{
    public string Classification { get; set; } = "Food";
    public List<FoodEstimate> Foods { get; set; } = [];
    public List<ExerciseEstimate> Exercises { get; set; } = [];
    [JsonIgnore] public int TotalCalories => Foods.Sum(x => x.Calories);
    [JsonIgnore] public decimal TotalProtein => Foods.Sum(x => x.Protein);
    [JsonIgnore] public decimal TotalFat => Foods.Sum(x => x.Fat);
    [JsonIgnore] public decimal TotalCarbohydrates => Foods.Sum(x => x.Carbohydrates);

    public int RemoveAggregateFoodRows()
    {
        if (Foods.Count < 2) return 0;
        var detailFoods = Foods.Where(x => !IsAggregateFoodRow(x)).ToList();
        if (detailFoods.Count == 0) return 0;
        var detailCalories = detailFoods.Sum(x => x.Calories);
        return Foods.RemoveAll(x => IsAggregateFoodRow(x) && Math.Abs(x.Calories - detailCalories) <= 2);
    }

    public string CreatePhotoSummary(int maxLength = 100)
    {
        var foods = string.Join("、", Foods.Select(x => string.IsNullOrWhiteSpace(x.Amount) ? x.Name : $"{x.Name} {x.Amount}"));
        var summary = $"{(string.IsNullOrWhiteSpace(foods) ? "食事" : foods)}（写真から推定）";
        var text = new StringInfo(summary);
        if (text.LengthInTextElements <= maxLength) return summary;
        return text.SubstringByTextElements(0, maxLength - 1) + "…";
    }

    static bool IsAggregateFoodRow(FoodEstimate food) => IsAggregateLabel(food.Name);

    static bool IsAggregateLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var normalized = value.Replace(" ", "", StringComparison.Ordinal)
            .Replace("　", "", StringComparison.Ordinal)
            .Trim('(', ')', '（', '）', ':', '：', '-', '－')
            .ToLowerInvariant();
        return normalized.Contains("合計", StringComparison.Ordinal) ||
            normalized.Contains("総計", StringComparison.Ordinal) ||
            normalized.Contains("小計", StringComparison.Ordinal) ||
            normalized.Contains("総カロリー", StringComparison.Ordinal) ||
            normalized.StartsWith("total", StringComparison.Ordinal) ||
            normalized is "全体" or "食事全体" or "料理全体" or "subtotal" or "grandtotal";
    }
}
public interface ICalorieEstimationService
{
    Task<EstimationResult> EstimateAsync(string text, ProfileForEstimation? profile, CancellationToken cancellationToken);
    Task<EstimationResult> EstimateAsync(string text, EstimationImage? image, ProfileForEstimation? profile, CancellationToken cancellationToken);
}

public sealed class CalorieEstimationService(HttpClient http, IOptions<OpenAiOptions> options, ILogger<CalorieEstimationService> logger) : ICalorieEstimationService
{
    static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public static JsonElement CreateResponseSchema()
    {
        static object Text(int maxLength) => new { type = "string", maxLength };
        static object Number(string type, decimal maximum) => new { type, minimum = 0, maximum };
        static object NullableNumber(string type, decimal maximum) => new { type = new[] { type, "null" }, minimum = 0, maximum };
        var food = new { type = "object", properties = new Dictionary<string, object> { ["name"] = Text(200), ["amount"] = Text(100), ["calories"] = Number("integer", 10000), ["protein"] = Number("number", 1000), ["fat"] = Number("number", 1000), ["carbohydrates"] = Number("number", 2000) }, required = new[] { "name", "amount", "calories", "protein", "fat", "carbohydrates" }, additionalProperties = false };
        var exercise = new { type = "object", properties = new Dictionary<string, object> { ["name"] = Text(200), ["durationMinutes"] = NullableNumber("integer", 1440), ["distanceKm"] = NullableNumber("number", 1000), ["sets"] = NullableNumber("integer", 1000), ["repetitions"] = NullableNumber("integer", 100000), ["weightKg"] = NullableNumber("number", 1000), ["notes"] = new { type = new[] { "string", "null" }, maxLength = 500 }, ["caloriesBurned"] = Number("integer", 10000) }, required = new[] { "name", "durationMinutes", "distanceKm", "sets", "repetitions", "weightKg", "notes", "caloriesBurned" }, additionalProperties = false };
        return JsonSerializer.SerializeToElement(new { type = "object", properties = new Dictionary<string, object> { ["classification"] = new { type = "string", @enum = new[] { "Food", "Exercise", "Mixed" } }, ["foods"] = new { type = "array", maxItems = 20, items = food }, ["exercises"] = new { type = "array", maxItems = 20, items = exercise } }, required = new[] { "classification", "foods", "exercises" }, additionalProperties = false });
    }

    public Task<EstimationResult> EstimateAsync(string text, ProfileForEstimation? profile, CancellationToken ct) =>
        EstimateAsync(text, null, profile, ct);

    public async Task<EstimationResult> EstimateAsync(string text, EstimationImage? image, ProfileForEstimation? profile, CancellationToken ct)
    {
        var key = options.Value.ApiKey ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("OpenAI APIキーが設定されていません。");
        var hasImage = image is not null;
        var normalizedText = string.IsNullOrWhiteSpace(text) ? "補足なし" : text.Trim();
        var prompt = hasImage
            ? $"添付された食事写真から、写っている食品と量を一般的な目安として推定し、FoodとしてカロリーとPFCを概算してください。入力された補足がある場合は写真より優先してください。写真にない食品を推測で追加せず、値は非負にしてください。補足: {normalizedText}\nプロフィール: {(profile is null ? "未設定" : JsonSerializer.Serialize(profile))}"
            : $"次の入力をFood/Exercise/Mixedに分類し、一般的な目安として概算してください。値は非負にしてください。入力: {normalizedText}\nプロフィール: {(profile is null ? "未設定" : JsonSerializer.Serialize(profile))}";

        var userContent = new List<object> { new { type = "input_text", text = prompt } };
        if (image is not null)
        {
            userContent.Add(new
            {
                type = "input_image",
                image_url = $"data:{image.MediaType};base64,{Convert.ToBase64String(image.Bytes)}",
                detail = "high"
            });
        }

        var body = new
        {
            model = options.Value.Model,
            max_output_tokens = 1200,
            store = false,
            input = new object[]
            {
                new { role = "system", content = (object)"日本語の食事・運動記録を概算するアシスタントです。過度な精度を装わず、一般的な目安を返してください。foodsには個別の食品・料理だけを列挙し、合計・総計・小計などの集計行を含めないでください。合計値はアプリ側で計算します。" },
                new { role = "user", content = (object)userContent }
            },
            text = new { format = new { type = "json_schema", name = "calorie_estimate", strict = true, schema = CreateResponseSchema() } }
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "responses") { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("AIの解析がタイムアウトしました。少し時間をおいてもう一度お試しください。");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "OpenAI request could not be sent");
            throw new InvalidOperationException("AIサービスへ接続できませんでした。少し時間をおいてもう一度お試しください。");
        }
        using (response)
        {
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("OpenAI request failed with {Status}", response.StatusCode);
            throw new InvalidOperationException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "OpenAI APIキーが無効です。ローカル設定を確認してください。",
                HttpStatusCode.Forbidden => "OpenAI APIを利用する権限がありません。APIキーのプロジェクト権限を確認してください。",
                HttpStatusCode.TooManyRequests => "OpenAI APIの利用上限またはレート上限に達しました。利用状況を確認してから再度お試しください。",
                HttpStatusCode.BadRequest => "AIへのリクエスト内容が受け付けられませんでした。モデル設定を確認してください。",
                _ => "AIサービスへ接続できませんでした。しばらくしてから再度お試しください。"
            });
        }
        EstimationResult result;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var output = doc.RootElement.GetProperty("output").EnumerateArray().SelectMany(x => x.GetProperty("content").EnumerateArray()).First(x => x.GetProperty("type").GetString() == "output_text").GetProperty("text").GetString();
            result = JsonSerializer.Deserialize<EstimationResult>(output!, JsonOptions) ?? throw new JsonException("Empty structured output.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "OpenAI response could not be parsed");
            throw new InvalidOperationException("AIの応答を読み取れませんでした。もう一度お試しください。");
        }
        if (result.Classification is not ("Food" or "Exercise" or "Mixed") || result.Foods.Count > 20 || result.Exercises.Count > 20 ||
            result.Foods.Any(x => string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200 || x.Amount.Length > 100 || x.Calories is < 0 or > 10000 || x.Protein is < 0 or > 1000 || x.Fat is < 0 or > 1000 || x.Carbohydrates is < 0 or > 2000) ||
            result.Exercises.Any(x => string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200 || x.Notes?.Length > 500 || x.CaloriesBurned is < 0 or > 10000 || x.DurationMinutes is < 0 or > 1440 || x.DistanceKm is < 0 or > 1000 || x.Sets is < 0 or > 1000 || x.Repetitions is < 0 or > 100000 || x.WeightKg is < 0 or > 1000))
            throw new InvalidOperationException("AI応答の値が不正です。もう一度お試しください。");
        var removedAggregateRows = result.RemoveAggregateFoodRows();
        if (removedAggregateRows > 0)
            logger.LogInformation("Removed {Count} aggregate food row(s) from the OpenAI response", removedAggregateRows);
        if (hasImage && result.Foods.Count == 0)
            throw new InvalidOperationException("写真から食事を判別できませんでした。料理がはっきり写った写真で、もう一度お試しください。");
        return result;
        }
    }
}
