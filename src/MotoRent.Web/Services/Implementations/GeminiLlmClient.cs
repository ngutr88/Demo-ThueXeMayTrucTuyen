using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MotoRent.Web.Models.Options;
using MotoRent.Web.Services.Interfaces;

namespace MotoRent.Web.Services.Implementations;

/// <summary>
/// Triển khai gọi Google Gemini REST API từ tầng máy chủ với cơ chế bảo vệ API Key qua header x-goog-api-key
/// và ngắt chờ (timeout) chặt chẽ theo cấu hình GeminiOptions (docs/08 Mục 4).
/// </summary>
public class GeminiLlmClient : ILlmClient
{
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;
    private readonly ILogger<GeminiLlmClient> _logger;

    public GeminiLlmClient(
        HttpClient httpClient,
        IOptions<GeminiOptions> options,
        ILogger<GeminiLlmClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> GenerateReplyAsync(string systemPrompt, string userContent, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException("Gemini API key is not configured.");
        }

        var endpoint = string.IsNullOrWhiteSpace(_options.Endpoint)
            ? "https://generativelanguage.googleapis.com/v1beta/models"
            : _options.Endpoint.TrimEnd('/');

        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? "gemini-3.5-flash-lite"
            : _options.Model.Trim();

        var url = $"{endpoint}/{model}:generateContent";

        var payload = new
        {
            system_instruction = new
            {
                parts = new[]
                {
                    new { text = systemPrompt }
                }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = userContent }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2,
                maxOutputTokens = 600
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", _options.ApiKey.Trim());
        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        var timeoutSeconds = _options.TimeoutSeconds > 0 ? _options.TimeoutSeconds : 10;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            timeoutCts.Token);

        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Gemini quota exceeded (HTTP 429) trên model {Model}.", model);
            }
            else
            {
                _logger.LogWarning(
                    "Gemini REST API trả mã lỗi HTTP {StatusCode} trên model {Model}.",
                    (int)response.StatusCode,
                    model);
            }

            throw new HttpRequestException(
                $"Gemini REST API returned non-success status {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        var rawJson = await response.Content.ReadAsStringAsync(timeoutCts.Token);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            _logger.LogWarning("Gemini REST API trả về thân phản hồi rỗng trên model {Model}.", model);
            throw new HttpRequestException("Gemini REST API returned an empty response body.");
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            if (root.TryGetProperty("candidates", out var candidates) &&
                candidates.ValueKind == JsonValueKind.Array &&
                candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.ValueKind == JsonValueKind.Array &&
                    parts.GetArrayLength() > 0)
                {
                    var sb = new StringBuilder();
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textProp) &&
                            textProp.ValueKind == JsonValueKind.String)
                        {
                            sb.Append(textProp.GetString());
                        }
                    }

                    var extracted = sb.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(extracted))
                    {
                        return extracted;
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Không thể phân tích cú pháp JSON phản hồi từ Gemini trên model {Model}.", model);
            throw new HttpRequestException("Invalid JSON payload returned from Gemini REST API.", ex);
        }

        _logger.LogWarning("Gemini REST API không trả về nội dung ứng viên hợp lệ trên model {Model}.", model);
        throw new HttpRequestException("Gemini REST API returned no valid text candidate.");
    }
}
