// Tương tác AJAX xem trước Quyết toán Phí trả trễ & Cấn trừ tiền cọc trên màn hình A05 (docs/08 Mục 2.3)
document.addEventListener("DOMContentLoaded", function () {
    const form = document.getElementById("settlementForm");
    if (!form) {
        return;
    }

    const orderId = form.getAttribute("data-order-id");
    const previewUrl = form.getAttribute("data-preview-url") || "/Admin/Orders/PreviewSettlement";
    const netRevenueBefore = Number(form.getAttribute("data-net-revenue-before") || "0");

    const returnAtInput = document.getElementById("settleReturnActualAt");
    const finalLateFeeInput = document.getElementById("settleFinalLateFee");
    const resetSuggestedBtn = document.getElementById("btnResetSuggestedLateFee");
    const damageFeeInput = document.getElementById("settleDamageFee");
    const useOffsetSwitch = document.getElementById("settleUseDepositOffset");
    const confirmCheckbox = document.getElementById("settleConfirmIrreversible");
    const submitBtn = document.getElementById("btnSubmitSettlement");
    const previewError = document.getElementById("settlementPreviewError");

    const adjustmentGroup = document.getElementById("adjustmentNoteGroup");
    const adjustmentInput = document.getElementById("settleAdjustmentNote");

    const lateBadge = document.getElementById("previewLateStatusBadge");
    const suggestedLabel = document.getElementById("previewSuggestedLateFeeLabel");
    const remainingRentalEl = document.getElementById("previewRemainingRental");
    const totalSurchargeEl = document.getElementById("previewTotalSurcharge");
    const totalPayableEl = document.getElementById("previewTotalPayable");
    const depositHeldEl = document.getElementById("previewDepositHeld");
    const depositOffsetEl = document.getElementById("previewDepositOffset");
    const projectedRevenueEl = document.getElementById("previewProjectedNetRevenue");

    const headlineCard = document.getElementById("settlementHeadlineCard");
    const headlineLabel = document.getElementById("settlementHeadlineLabel");
    const bigAmountEl = document.getElementById("settlementBigAmount");
    const subHintEl = document.getElementById("settlementSubHint");

    const vndFormatter = new Intl.NumberFormat("vi-VN");
    let latestSuggestedLateFee = Number(finalLateFeeInput ? finalLateFeeInput.value : 0) || 0;
    let latestServerPreview = null;
    let isManualLateFeeOverride = false;
    let latestReqId = 0;
    let debounceTimer = null;
    let previewReady = false;

    function formatVnd(amount) {
        return vndFormatter.format(Math.round(Number(amount) || 0)) + " đ";
    }

    function syncSubmitButtonState() {
        if (!submitBtn || !confirmCheckbox) {
            return;
        }
        if (form.dataset.submitting === "true") {
            return;
        }
        confirmCheckbox.disabled = !previewReady;
        submitBtn.disabled = !previewReady || !confirmCheckbox.checked;
    }

    function invalidatePreview(message) {
        ++latestReqId;
        previewReady = false;
        latestServerPreview = null;
        if (confirmCheckbox) confirmCheckbox.checked = false;
        if (previewError) {
            previewError.textContent = message;
            previewError.classList.remove("d-none");
        }
        if (headlineLabel) headlineLabel.textContent = "CHƯA THỂ CHỐT QUYẾT TOÁN";
        if (bigAmountEl) bigAmountEl.textContent = "—";
        if (subHintEl) subHintEl.textContent = message;
        syncSubmitButtonState();
    }

    function syncAdjustmentVisibility(currentLateFee, suggestedFee) {
        const diff = Math.round(currentLateFee) !== Math.round(suggestedFee);
        if (!adjustmentGroup || !adjustmentInput) {
            return;
        }

        if (diff) {
            adjustmentGroup.classList.remove("d-none");
            adjustmentInput.required = true;
        } else {
            adjustmentGroup.classList.add("d-none");
            adjustmentInput.required = false;
        }
    }

    function renderCalculatedView(basePreview) {
        if (!basePreview || !previewReady) {
            return;
        }

        const remainingRental = Math.max(0, Number(basePreview.expectedRentalAmount) - Number(basePreview.alreadyPaidRental));
        const depositCollected = Number(basePreview.depositCollected);
        const finalLateFee = Math.max(0, Number(finalLateFeeInput ? finalLateFeeInput.value : basePreview.suggestedLateFee) || 0);
        const damageFee = Math.max(0, Number(damageFeeInput ? damageFeeInput.value : 0) || 0);
        const useOffset = useOffsetSwitch ? useOffsetSwitch.checked : true;

        const totalSurcharge = finalLateFee + damageFee;
        const totalPayableNow = remainingRental + totalSurcharge;

        let depositOffsetAmount = 0;
        let cashRefundToCustomer = 0;
        let additionalCashFromCustomer = 0;

        if (useOffset) {
            depositOffsetAmount = Math.min(depositCollected, totalPayableNow);
            cashRefundToCustomer = Math.max(0, depositCollected - depositOffsetAmount);
            additionalCashFromCustomer = Math.max(0, totalPayableNow - depositOffsetAmount);
        } else {
            depositOffsetAmount = 0;
            cashRefundToCustomer = depositCollected;
            additionalCashFromCustomer = totalPayableNow;
        }

        const projectedNetRevenue = netRevenueBefore + totalPayableNow;

        if (suggestedLabel) suggestedLabel.textContent = formatVnd(basePreview.suggestedLateFee);
        if (remainingRentalEl) remainingRentalEl.textContent = formatVnd(remainingRental);
        if (totalSurchargeEl) totalSurchargeEl.textContent = formatVnd(totalSurcharge);
        if (totalPayableEl) totalPayableEl.textContent = formatVnd(totalPayableNow);
        if (depositHeldEl) depositHeldEl.textContent = formatVnd(depositCollected);
        if (depositOffsetEl) depositOffsetEl.textContent = formatVnd(depositOffsetAmount);
        if (projectedRevenueEl) projectedRevenueEl.textContent = formatVnd(projectedNetRevenue);

        if (lateBadge) {
            if (basePreview.lateDays > 0) {
                lateBadge.className = "mr-badge mr-badge-danger";
                lateBadge.innerHTML = '<i class="bi bi-clock-history"></i><span>Trả trễ ' +
                    vndFormatter.format(basePreview.lateMinutes) + " phút (" + basePreview.lateDays + " ngày tính phí)</span>";
            } else {
                lateBadge.className = "mr-badge mr-badge-inprogress";
                lateBadge.innerHTML = '<i class="bi bi-check-circle-fill"></i><span>Đúng hạn / Trong ' +
                    basePreview.graceMinutes + " phút ân hạn</span>";
            }
        }

        syncAdjustmentVisibility(finalLateFee, basePreview.suggestedLateFee);

        // Cập nhật hộp con số lớn nổi bật nhất để Admin không bao giờ nhầm tiền hoàn vs tiền thu thêm
        if (headlineCard && headlineLabel && bigAmountEl && subHintEl) {
            if (!useOffset && additionalCashFromCustomer > 0 && cashRefundToCustomer > 0) {
                headlineCard.style.backgroundColor = "#EFF6FF";
                headlineCard.style.borderColor = "#93C5FD";
                headlineCard.style.color = "#1E40AF";
                headlineLabel.textContent = "THU RIÊNG TIỀN THUÊ & HOÀN ĐỦ CỌC";
                bigAmountEl.textContent = "Hoàn cọc " + formatVnd(cashRefundToCustomer);
                subHintEl.innerHTML = "Đồng thời thu của khách: <strong>" + formatVnd(additionalCashFromCustomer) + "</strong> • Cọc giữ hộ sau chốt: <strong>0 đ</strong>";
            } else if (additionalCashFromCustomer > 0) {
                headlineCard.style.backgroundColor = "#FEF2F2";
                headlineCard.style.borderColor = "#FCA5A5";
                headlineCard.style.color = "#991B1B";
                headlineLabel.textContent = "KHÁCH CẦN TRẢ THÊM TẠI QUẦY";
                bigAmountEl.textContent = formatVnd(additionalCashFromCustomer);
                subHintEl.innerHTML = "Đã cấn trừ hết <strong>" + formatVnd(depositOffsetAmount) + "</strong> tiền cọc • Cọc giữ hộ sau chốt: <strong>0 đ</strong>";
            } else if (cashRefundToCustomer > 0) {
                headlineCard.style.backgroundColor = "#DCFCE7";
                headlineCard.style.borderColor = "#86EFAC";
                headlineCard.style.color = "#166534";
                headlineLabel.textContent = "CỬA HÀNG HOÀN LẠI KHÁCH";
                bigAmountEl.textContent = formatVnd(cashRefundToCustomer);
                subHintEl.innerHTML = "Đã cấn trừ <strong>" + formatVnd(depositOffsetAmount) + "</strong> từ cọc • Cọc giữ hộ sau chốt: <strong>0 đ</strong>";
            } else {
                headlineCard.style.backgroundColor = "#E2E8F0";
                headlineCard.style.borderColor = "#CBD5E1";
                headlineCard.style.color = "#0F172A";
                headlineLabel.textContent = "ĐÃ CẤN TRỪ VỪA ĐỦ TIỀN CỌC";
                bigAmountEl.textContent = "0 đ";
                subHintEl.innerHTML = "Không phát sinh thu thêm hay hoàn tiền mặt • Cọc giữ hộ sau chốt: <strong>0 đ</strong>";
            }
        }
    }

    async function fetchServerPreview(syncSuggestedIntoInput) {
        const returnActualAt = returnAtInput ? returnAtInput.value : "";
        const damageFee = Math.max(0, Number(damageFeeInput ? damageFeeInput.value : 0) || 0);
        const useOffset = useOffsetSwitch ? useOffsetSwitch.checked : true;

        invalidatePreview("Đang kiểm tra lại số liệu quyết toán, vui lòng chờ.");
        if (!orderId || !returnActualAt) {
            invalidatePreview("Vui lòng nhập đầy đủ thời điểm trả xe để tính quyết toán.");
            return;
        }

        const reqId = latestReqId;
        try {
            const params = new URLSearchParams({
                orderId: orderId,
                returnActualAt: returnActualAt,
                damageOrOtherFee: String(damageFee),
                useDepositOffset: String(useOffset)
            });

            const resp = await fetch(previewUrl + "?" + params.toString(), {
                method: "GET",
                headers: { "Accept": "application/json" }
            });

            const data = (resp.headers.get("content-type") || "").includes("application/json")
                ? await resp.json() : null;
            if (reqId !== latestReqId) {
                return;
            }
            if (!resp.ok || !data || data.isValid === false || Number(data.depositCollected) < 0) {
                invalidatePreview(data && data.message
                    ? data.message : "Không thể xác minh số liệu quyết toán. Vui lòng thử lại hoặc tải lại trang.");
                return;
            }

            latestServerPreview = data;
            previewReady = true;
            if (previewError) previewError.classList.add("d-none");
            latestSuggestedLateFee = Number(data.suggestedLateFee) || 0;

            if (syncSuggestedIntoInput && finalLateFeeInput && !isManualLateFeeOverride) {
                finalLateFeeInput.value = Math.round(latestSuggestedLateFee);
            }

            renderCalculatedView(data);
            syncSubmitButtonState();
        } catch (_e) {
            if (reqId === latestReqId)
                invalidatePreview("Không kết nối được máy chủ để xác minh tiền quyết toán. Vui lòng thử lại hoặc tải lại trang.");
        }
    }

    function scheduleServerPreview(syncSuggested) {
        invalidatePreview("Đang cập nhật số liệu quyết toán, vui lòng chờ.");
        if (debounceTimer) {
            clearTimeout(debounceTimer);
        }
        debounceTimer = setTimeout(function () {
            fetchServerPreview(syncSuggested);
        }, 180);
    }

    if (returnAtInput) {
        returnAtInput.addEventListener("change", function () {
            isManualLateFeeOverride = false;
            fetchServerPreview(true);
        });
    }

    if (damageFeeInput) {
        damageFeeInput.addEventListener("input", function () {
            if (latestServerPreview) {
                renderCalculatedView(latestServerPreview);
            }
            scheduleServerPreview(false);
        });
    }

    if (useOffsetSwitch) {
        useOffsetSwitch.addEventListener("change", function () {
            if (latestServerPreview) {
                renderCalculatedView(latestServerPreview);
            }
            fetchServerPreview(false);
        });
    }

    if (finalLateFeeInput) {
        finalLateFeeInput.addEventListener("input", function () {
            if (confirmCheckbox) confirmCheckbox.checked = false;
            syncSubmitButtonState();
            isManualLateFeeOverride = Math.round(Number(finalLateFeeInput.value) || 0) !== Math.round(latestSuggestedLateFee);
            if (latestServerPreview) {
                renderCalculatedView(latestServerPreview);
            }
        });
    }

    if (resetSuggestedBtn && finalLateFeeInput) {
        resetSuggestedBtn.addEventListener("click", function () {
            if (confirmCheckbox) confirmCheckbox.checked = false;
            syncSubmitButtonState();
            isManualLateFeeOverride = false;
            finalLateFeeInput.value = Math.round(latestSuggestedLateFee);
            if (adjustmentInput) {
                adjustmentInput.value = "";
            }
            if (latestServerPreview) {
                renderCalculatedView(latestServerPreview);
            }
        });
    }

    if (confirmCheckbox) {
        confirmCheckbox.addEventListener("change", syncSubmitButtonState);
    }

    // Capture trước bộ chống bấm đúp chung để không khóa form vĩnh viễn khi preview lỗi.
    form.addEventListener("submit", function (event) {
        if (!previewReady || !confirmCheckbox || !confirmCheckbox.checked) {
            event.preventDefault();
            event.stopImmediatePropagation();
            syncSubmitButtonState();
        }
    }, true);

    syncSubmitButtonState();
    fetchServerPreview(false);
});
