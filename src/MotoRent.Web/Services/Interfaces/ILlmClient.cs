namespace MotoRent.Web.Services.Interfaces;

/// <summary>
/// Giao diện kết nối dịch vụ mô hình ngôn ngữ lớn (LLM) ở phía máy chủ (NFR-04).
/// </summary>
public interface ILlmClient
{
    Task<string> GenerateReplyAsync(string systemPrompt, string userContent, CancellationToken ct = default);
}
