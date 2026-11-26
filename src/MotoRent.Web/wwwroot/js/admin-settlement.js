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
        submitBtn.disabled = !confirmCheckbox.checked;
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
        if (!basePreview) {
            return;
        }

        const remainingRental = Math.max(0, Number(basePreview.expectedRentalAmount) - Number(basePreview.alreadyPaidRental));
        const depositCollected = Math.max(0, Number(basePreview.depositCollected));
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

        if (!orderId || !returnActualAt) {
            return;
        }

        const reqId = ++latestReqId;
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

            if (!resp.ok) {
                return;
            }

            const data = await resp.json();
            if (reqId !== latestReqId) {
                return;
            }

            latestServerPreview = data;
            latestSuggestedLateFee = Number(data.suggestedLateFee) || 0;

            if (syncSuggestedIntoInput && finalLateFeeInput && !isManualLateFeeOverride) {
                finalLateFeeInput.value = Math.round(latestSuggestedLateFee);
            }

            renderCalculatedView(data);
        } catch (_e) {
            // Giữ nguyên số liệu tạm tính hiện tại nếu mạng LAN gián đoạn thoáng qua
        }
    }

    function scheduleServerPreview(syncSuggested) {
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
            isManualLateFeeOverride = Math.round(Number(finalLateFeeInput.value) || 0) !== Math.round(latestSuggestedLateFee);
            if (latestServerPreview) {
                renderCalculatedView(latestServerPreview);
            }
        });
    }

    if (resetSuggestedBtn && finalLateFeeInput) {
        resetSuggestedBtn.addEventListener("click", function () {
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

    syncSubmitButtonState();
    fetchServerPreview(false);
});
