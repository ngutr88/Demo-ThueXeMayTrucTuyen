// Module Trợ lý Chatbot AI MotoRent (Chống XSS tuyệt đối TC-27, hỗ trợ Fallback Mode TC-28 & Văn bản thuần TC-29)
(function () {
    "use strict";

    function escapeHtml(unsafeText) {
        return String(unsafeText ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function formatSafePlainTextHtml(plainText) {
        const escaped = escapeHtml(plainText);
        return escaped.replace(/\r?\n/g, "<br>");
    }

    document.addEventListener("DOMContentLoaded", function () {
        const widget = document.getElementById("mrChatWidget");
        if (!widget) {
            return;
        }

        const askUrl = widget.getAttribute("data-ask-url") || "/Chat/Ask";
        const maxLength = parseInt(widget.getAttribute("data-max-length") || "500", 10);

        const panel = document.getElementById("mrChatPanel");
        const toggleBtn = document.getElementById("mrChatToggleBtn");
        const closeBtn = document.getElementById("mrChatCloseBtn");
        const messagesEl = document.getElementById("mrChatMessages");
        const form = document.getElementById("mrChatForm");
        const input = document.getElementById("mrChatInput");
        const sendBtn = document.getElementById("mrChatSendBtn");
        const charCountEl = document.getElementById("mrChatCharCount");
        const quickPromptBtns = widget.querySelectorAll("[data-chat-prompt]");

        let isSending = false;

        function scrollToBottom() {
            messagesEl.scrollTop = messagesEl.scrollHeight;
        }

        function updateCharCount() {
            if (charCountEl && input) {
                charCountEl.textContent = input.value.length + "/" + maxLength;
            }
        }

        function openPanel() {
            panel.classList.remove("d-none");
            toggleBtn.classList.add("d-none");
            toggleBtn.setAttribute("aria-expanded", "true");
            scrollToBottom();
            setTimeout(function () {
                if (!panel.classList.contains("d-none")) input.focus();
            }, 50);
        }

        function closePanel() {
            panel.classList.add("d-none");
            toggleBtn.classList.remove("d-none");
            toggleBtn.setAttribute("aria-expanded", "false");
            toggleBtn.focus();
        }

        function setBusyState(busy) {
            isSending = busy;
            sendBtn.disabled = busy;
            input.readOnly = busy;
            quickPromptBtns.forEach(function (btn) {
                btn.disabled = busy;
            });
            sendBtn.innerHTML = busy
                ? '<span class="spinner-border spinner-border-sm" role="status" aria-hidden="true"></span>'
                : '<i class="bi bi-send-fill"></i>';
        }

        function appendUserBubble(questionText) {
            const bubble = document.createElement("div");
            bubble.className = "mr-chat-bubble mr-chat-bubble-user";
            // Dùng textContent nguyên bản để triệt tiêu 100% nguy cơ thực thi mã độc XSS từ phía người dùng
            bubble.textContent = questionText;
            messagesEl.appendChild(bubble);
            scrollToBottom();
        }

        function appendBotPlainTextBubble(replyText, isLocalClock) {
            const bubble = document.createElement("div");
            bubble.className = "mr-chat-bubble mr-chat-bubble-bot";

            const provider = document.createElement("div");
            provider.className = "small fw-semibold text-primary mb-1";
            provider.textContent = isLocalClock ? "Đồng hồ MotoRent" : "Gemini · trả lời theo dữ liệu cửa hàng";

            const body = document.createElement("div");
            body.innerHTML = formatSafePlainTextHtml(replyText);

            bubble.appendChild(provider);
            bubble.appendChild(body);
            messagesEl.appendChild(bubble);
            scrollToBottom();
        }

        function appendFallbackBox(replyText, matchedFaqs) {
            const box = document.createElement("div");
            box.className = "mr-chat-fallback-box";

            const headerRow = document.createElement("div");
            headerRow.className = "fw-bold mb-1 d-flex align-items-center gap-1";
            const icon = document.createElement("i");
            icon.className = "bi bi-info-circle-fill";
            const titleSpan = document.createElement("span");
            titleSpan.textContent = "Chế độ Tra cứu Nhanh (Dự phòng)";
            headerRow.appendChild(icon);
            headerRow.appendChild(titleSpan);
            box.appendChild(headerRow);

            const intro = document.createElement("div");
            intro.textContent = replyText || "Trợ lý AI tạm thời bận. Mời bạn xem thông tin chính sách chuẩn dưới đây:";
            box.appendChild(intro);

            if (Array.isArray(matchedFaqs) && matchedFaqs.length > 0) {
                matchedFaqs.forEach(function (faq) {
                    const card = document.createElement("div");
                    card.className = "mr-chat-fallback-card";

                    if (faq.categoryLabel) {
                        const catBadge = document.createElement("div");
                        catBadge.className = "fw-semibold text-uppercase";
                        catBadge.style.fontSize = "0.68rem";
                        catBadge.style.opacity = "0.85";
                        catBadge.textContent = faq.categoryLabel;
                        card.appendChild(catBadge);
                    }

                    const qEl = document.createElement("div");
                    qEl.className = "fw-bold mb-1";
                    qEl.textContent = faq.question || "";
                    card.appendChild(qEl);

                    const aEl = document.createElement("div");
                    aEl.innerHTML = formatSafePlainTextHtml(faq.answer || "");
                    card.appendChild(aEl);

                    box.appendChild(card);
                });
            }

            messagesEl.appendChild(box);
            scrollToBottom();
        }

        function createTypingBubble() {
            const typing = document.createElement("div");
            typing.className = "mr-chat-bubble mr-chat-bubble-bot text-secondary fst-italic";
            typing.innerHTML = '<span class="spinner-grow spinner-grow-sm text-primary me-2" role="status" aria-hidden="true"></span>Đang xử lý câu hỏi...';
            messagesEl.appendChild(typing);
            scrollToBottom();
            return typing;
        }

        async function sendQuestion(rawQuestion) {
            if (isSending) {
                return;
            }

            const question = (rawQuestion || "").trim();
            if (!question) {
                if (!panel.classList.contains("d-none")) input.focus();
                return;
            }

            if (question.length > maxLength) {
                appendFallbackBox("Câu hỏi không được vượt quá " + maxLength + " ký tự. Vui lòng rút gọn nội dung.", []);
                return;
            }

            appendUserBubble(question);
            input.value = "";
            updateCharCount();

            setBusyState(true);
            const typingBubble = createTypingBubble();

            try {
                const tokenInput = form.querySelector('input[name="__RequestVerificationToken"]');
                const csrfToken = tokenInput ? tokenInput.value : "";

                const response = await fetch(askUrl, {
                    method: "POST",
                    credentials: "same-origin",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": csrfToken,
                        "X-Requested-With": "XMLHttpRequest"
                    },
                    body: JSON.stringify({ question: question })
                });

                const contentType = response.headers.get("content-type") || "";
                let data = null;
                if (contentType.indexOf("application/json") !== -1) {
                    data = await response.json();
                }

                typingBubble.remove();

                if (!data) {
                    if (response.status === 400) {
                        appendFallbackBox("Phiên làm việc vừa thay đổi. Vui lòng tải lại trang (F5) rồi gửi lại câu hỏi nhé!", []);
                    } else {
                        appendFallbackBox("Kết nối tới máy chủ tạm thời gián đoạn. Bạn vẫn có thể tra cứu xe trực tiếp trên website!", []);
                    }
                    return;
                }

                if (response.status === 429 || data.errorCode === "RATE_LIMITED") {
                    appendFallbackBox(data.reply || "Bạn đang gửi câu hỏi quá nhanh. Vui lòng đợi ít giây rồi thử lại nhé!", []);
                    return;
                }

                if (!response.ok || data.success === false) {
                    appendFallbackBox(data.reply || "Không thể xử lý câu hỏi lúc này. Vui lòng thử lại sau.", []);
                    return;
                }

                if (data.isFallback === true) {
                    appendFallbackBox(data.reply, data.matchedFaqs || []);
                } else {
                    appendBotPlainTextBubble(data.reply || "", data.isLocalClock);
                }
            } catch (_err) {
                typingBubble.remove();
                appendFallbackBox(
                    "Không thể kết nối mạng tới Trợ lý AI lúc này. Bạn vẫn có thể xem mục Chính sách thuê xe hoặc Tra cứu xe bình thường!",
                    []);
            } finally {
                setBusyState(false);
                if (!panel.classList.contains("d-none") && !document.querySelector(".modal.show")) {
                    input.focus();
                }
            }
        }

        toggleBtn.addEventListener("click", openPanel);
        closeBtn.addEventListener("click", closePanel);

        input.addEventListener("input", updateCharCount);

        form.addEventListener("submit", function (e) {
            e.preventDefault();
            sendQuestion(input.value);
        });

        quickPromptBtns.forEach(function (btn) {
            btn.addEventListener("click", function () {
                const promptText = btn.getAttribute("data-chat-prompt") || "";
                sendQuestion(promptText);
            });
        });

        document.addEventListener("keydown", function (e) {
            if (e.key === "Escape" && !panel.classList.contains("d-none")) {
                // Không đóng khung chat nếu đang có Bootstrap Modal mở đè lên trên
                if (!document.querySelector(".modal.show")) {
                    closePanel();
                }
            }
        });
    });
})();
