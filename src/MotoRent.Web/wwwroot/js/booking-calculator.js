// Tương tác AJAX kiểm tra lịch xe trống và tính giá dự kiến tức thời trên màn hình M05 (docs/08 Mục 2.1)
document.addEventListener("DOMContentLoaded", function () {
    const form = document.getElementById("bookingCreateForm");
    if (!form) {
        return;
    }

    const vehicleIdInput = document.getElementById("bookingVehicleId");
    const pickupInput = document.getElementById("bookingPickupAt");
    const returnInput = document.getElementById("bookingReturnAt");
    const submitBtn = document.getElementById("btnSubmitBooking");

    const box = document.getElementById("bookingAvailabilityBox");
    const icon = document.getElementById("bookingAvailabilityIcon");
    const title = document.getElementById("bookingAvailabilityTitle");
    const text = document.getElementById("bookingAvailabilityText");

    const durationEl = document.getElementById("summaryTotalDuration");
    const daysEl = document.getElementById("summaryRentalDays");
    const unitPriceEl = document.getElementById("summaryUnitPrice");
    const expectedRentalEl = document.getElementById("summaryExpectedRental");
    const requiredDepositEl = document.getElementById("summaryRequiredDeposit");

    const checkUrl = form.getAttribute("data-check-url") || "/Booking/CheckAvailability";
    const vndFormatter = new Intl.NumberFormat("vi-VN");

    let debounceTimer = null;
    let latestRequestSeq = 0;

    function formatVnd(amount) {
        return vndFormatter.format(Math.round(Number(amount) || 0)) + " đ";
    }

    function formatDurationMinutes(totalMinutes) {
        const mins = Math.max(0, Number(totalMinutes) || 0);
        const hours = Math.floor(mins / 60);
        const remainMins = mins % 60;
        if (remainMins === 0) {
            return hours + " giờ (" + vndFormatter.format(mins) + " phút)";
        }
        return hours + " giờ " + remainMins + " phút (" + vndFormatter.format(mins) + " phút)";
    }

    function setBoxStyle(state, heading, message) {
        if (!box) {
            return;
        }

        if (state === "available") {
            box.style.backgroundColor = "#F0FDF4";
            box.style.borderColor = "#86EFAC";
            box.style.color = "#166534";
            if (icon) icon.className = "bi bi-check-circle-fill fs-5 flex-shrink-0";
        } else if (state === "loading") {
            box.style.backgroundColor = "#EFF6FF";
            box.style.borderColor = "#93C5FD";
            box.style.color = "#1E40AF";
            if (icon) icon.className = "bi bi-hourglass-split fs-5 flex-shrink-0";
        } else {
            box.style.backgroundColor = "#FEE2E2";
            box.style.borderColor = "#FCA5A5";
            box.style.color = "#991B1B";
            if (icon) icon.className = "bi bi-x-octagon-fill fs-5 flex-shrink-0";
        }

        if (title) title.textContent = heading;
        if (text) text.textContent = message;
    }

    async function runAvailabilityCheck() {
        const vehicleId = vehicleIdInput ? vehicleIdInput.value : form.getAttribute("data-vehicle-id");
        const pickupAt = pickupInput ? pickupInput.value : "";
        const returnAt = returnInput ? returnInput.value : "";

        if (!vehicleId || !pickupAt || !returnAt) {
            setBoxStyle("error", "Chưa chọn đủ ngày giờ", "Vui lòng chọn đầy đủ thời điểm nhận xe và trả xe dự kiến.");
            if (submitBtn) submitBtn.disabled = true;
            return;
        }

        const reqSeq = ++latestRequestSeq;
        setBoxStyle("loading", "Đang kiểm tra lịch xe...", "Hệ thống đang đối chiếu lịch trống và tính toán chi phí theo chu kỳ 24 giờ.");
        if (submitBtn) submitBtn.disabled = true;

        try {
            const params = new URLSearchParams({
                vehicleId: vehicleId,
                pickupAt: pickupAt,
                returnAt: returnAt
            });

            const response = await fetch(checkUrl + "?" + params.toString(), {
                method: "GET",
                headers: { "Accept": "application/json" }
            });

            const data = await response.json();
            if (reqSeq !== latestRequestSeq) {
                return;
            }

            if (response.ok && data.isValidInput && data.isAvailable) {
                setBoxStyle(
                    "available",
                    "✓ Xe còn trống lịch trong khung giờ bạn chọn",
                    data.message || "Bạn có thể gửi yêu cầu đặt thuê ngay."
                );

                if (durationEl) durationEl.textContent = formatDurationMinutes(data.totalMinutes);
                if (daysEl) daysEl.textContent = data.rentalDays + " ngày";
                if (unitPriceEl && data.unitPrice) unitPriceEl.textContent = formatVnd(data.unitPrice) + "/ngày";
                if (expectedRentalEl) expectedRentalEl.textContent = formatVnd(data.expectedRentalAmount);
                if (requiredDepositEl && data.requiredDeposit !== undefined) {
                    requiredDepositEl.textContent = formatVnd(data.requiredDeposit);
                }

                if (submitBtn && form.dataset.submitting !== "true") {
                    submitBtn.disabled = false;
                }
            } else {
                const errHeading = data.errorCode === "VEHICLE_SCHEDULE_CONFLICT"
                    ? "✗ Trùng lịch giữ xe — Đã khóa nút đặt thuê"
                    : "✗ Khung giờ nhận/trả xe chưa hợp lệ";

                setBoxStyle(
                    "error",
                    errHeading,
                    data.message || "Vui lòng chọn lại khung giờ mở cửa (07:00 – 21:00) và không trùng lịch giữ xe."
                );

                if (durationEl) durationEl.textContent = "--";
                if (submitBtn) submitBtn.disabled = true;
            }
        } catch (_err) {
            if (reqSeq !== latestRequestSeq) {
                return;
            }
            setBoxStyle(
                "error",
                "Không thể kết nối kiểm tra lịch tức thời",
                "Vui lòng kiểm tra lại kết nối mạng nội bộ và thử đổi lại khung giờ."
            );
            if (submitBtn) submitBtn.disabled = true;
        }
    }

    function scheduleCheck() {
        if (debounceTimer) {
            clearTimeout(debounceTimer);
        }
        debounceTimer = setTimeout(runAvailabilityCheck, 200);
    }

    if (pickupInput) {
        pickupInput.addEventListener("change", runAvailabilityCheck);
        pickupInput.addEventListener("input", scheduleCheck);
    }

    if (returnInput) {
        returnInput.addEventListener("change", runAvailabilityCheck);
        returnInput.addEventListener("input", scheduleCheck);
    }

    // Chạy kiểm tra ngay khi mở màn hình M05 để cập nhật tổng số phút & trạng thái nút gửi
    runAvailabilityCheck();
});
