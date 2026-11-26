using MotoRent.Web.Services.Common;
using MotoRent.Web.ViewModels.Chat;

namespace MotoRent.Web.Services.Interfaces;

/// <summary>
/// Dịch vụ Trợ lý Chatbot AI kết hợp RAG nhẹ (PolicyFaqs + Xe sẵn sàng), Fallback chịu lỗi
/// và quản trị kho Hỏi đáp Chính sách (UC06, FR-30..36, NFR-08).
/// </summary>
public interface IChatbotService
{
    Task<ChatAskResponseVm> AskAsync(
        string question,
        int? userId,
        string sessionId,
        CancellationToken ct = default);

    Task<PolicyFaqFilterVm> GetFaqsForAdminAsync(
        string? category = null,
        string? keyword = null,
        CancellationToken ct = default);

    Task<PolicyFaqFormVm?> GetFaqForEditAsync(int id, CancellationToken ct = default);

    Task<ServiceResult> CreateFaqAsync(PolicyFaqFormVm model, CancellationToken ct = default);

    Task<ServiceResult> UpdateFaqAsync(PolicyFaqFormVm model, CancellationToken ct = default);

    Task<ServiceResult> ToggleFaqActiveAsync(int id, CancellationToken ct = default);

    Task<ServiceResult> DeleteFaqAsync(int id, CancellationToken ct = default);
}
