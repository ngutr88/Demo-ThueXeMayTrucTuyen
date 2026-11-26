using Microsoft.AspNetCore.Mvc;
using MotoRent.Web.Services.Interfaces;
using MotoRent.Web.ViewModels.Chat;

namespace MotoRent.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị Kho Hỏi đáp Chính sách cho Trợ lý Chatbot AI & trang Chính sách công khai (Màn A07 - FR-35).
/// </summary>
public class PolicyFaqsController : AdminBaseController
{
    private readonly IChatbotService _chatbotService;

    public PolicyFaqsController(IChatbotService chatbotService)
    {
        _chatbotService = chatbotService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? category = null, string? keyword = null, CancellationToken ct = default)
    {
        var vm = await _chatbotService.GetFaqsForAdminAsync(category, keyword, ct);
        return View(vm);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new PolicyFaqFormVm());
    }

    [HttpPost]
    public async Task<IActionResult> Create(PolicyFaqFormVm model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _chatbotService.CreateFaqAsync(model, ct);
        if (!result.Success)
        {
            ModelState.AddModelError(nameof(model.Category), result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var vm = await _chatbotService.GetFaqForEditAsync(id, ct);
        if (vm == null)
        {
            return NotFound();
        }

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, PolicyFaqFormVm model, CancellationToken ct = default)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _chatbotService.UpdateFaqAsync(model, ct);
        if (!result.Success)
        {
            if (result.ErrorCode == "NOT_FOUND")
            {
                return NotFound();
            }

            ModelState.AddModelError(nameof(model.Category), result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(
        int id,
        string? category = null,
        string? keyword = null,
        CancellationToken ct = default)
    {
        var result = await _chatbotService.ToggleFaqActiveAsync(id, ct);
        if (result.Success)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { category, keyword });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(
        int id,
        string? category = null,
        string? keyword = null,
        CancellationToken ct = default)
    {
        var result = await _chatbotService.DeleteFaqAsync(id, ct);
        if (result.Success)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { category, keyword });
    }
}
