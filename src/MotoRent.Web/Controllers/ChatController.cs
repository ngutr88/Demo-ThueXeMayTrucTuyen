using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Chat;

namespace MotoRent.Web.Controllers;

/// <summary>
/// Endpoint nội bộ xử lý AJAX hỏi đáp Trợ lý Chatbot AI (UC06 - docs/08 Mục 2.2).
/// </summary>
public class ChatController : Controller
{
    private const string ChatSessionCookieName = "MotoRent.ChatSession";
    private readonly IChatbotService _chatbotService;

    public ChatController(IChatbotService chatbotService)
    {
        _chatbotService = chatbotService;
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask([FromBody] ChatAskRequestVm? request, CancellationToken ct)
    {
        int? currentUserId = null;
        if (User.Identity?.IsAuthenticated == true &&
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId))
        {
            currentUserId = parsedUserId;
        }

        var sessionId = ResolveOrSetChatSessionId();
        var question = request?.Question ?? string.Empty;

        var res = await _chatbotService.AskAsync(question, currentUserId, sessionId, ct);

        if (!res.Success && res.ErrorCode == "INVALID_QUESTION")
        {
            return BadRequest(res);
        }

        if (!res.Success && res.ErrorCode == "RATE_LIMITED")
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, res);
        }

        return Ok(res);
    }

    private string ResolveOrSetChatSessionId()
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
        string token;

        if (Request.Cookies.TryGetValue(ChatSessionCookieName, out var rawCookie) &&
            !string.IsNullOrWhiteSpace(rawCookie))
        {
            var cleaned = Regex.Replace(rawCookie.Trim(), @"[^a-zA-Z0-9_-]", string.Empty);
            token = cleaned.Length > 0
                ? (cleaned.Length <= 36 ? cleaned : cleaned[..36])
                : ComputeClientFingerprint(ip);
        }
        else
        {
            token = ComputeClientFingerprint(ip);
            Response.Cookies.Append(ChatSessionCookieName, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                IsEssential = true,
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            });
        }

        var combined = $"{ip}|{token}";
        return combined.Length <= 100 ? combined : combined[..100];
    }

    private string ComputeClientFingerprint(string ip)
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        var raw = $"{ip}|{userAgent}";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hashBytes).ToLowerInvariant()[..16];
    }
}
