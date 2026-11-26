// Chống bấm đúp (Double-submit protection) cho toàn bộ biểu mẫu gắn data-prevent-double-submit="true"
document.addEventListener("DOMContentLoaded", function () {
    const forms = document.querySelectorAll("form[data-prevent-double-submit='true']");
    forms.forEach(function (form) {
        form.addEventListener("submit", function (e) {
            if (form.dataset.submitting === "true") {
                e.preventDefault();
                return;
            }
            if (!form.checkValidity()) {
                return;
            }
            form.dataset.submitting = "true";
            const submitBtns = form.querySelectorAll("button[type='submit']");
            submitBtns.forEach(function (btn) {
                btn.disabled = true;
                const loadingText = btn.getAttribute("data-loading-text") || "Đang xử lý...";
                btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>' + loadingText;
            });
        });
    });
});
