// Bảng điều khiển Quản trị cửa hàng (A01) — JS thuần điều khiển tab "Cần xử lý ngay", cuộn liên kết chéo và hộp thoại xác nhận
(function () {
    'use strict';

    document.addEventListener('DOMContentLoaded', function () {
        var dashboard = document.querySelector('.mr-admin-dashboard');
        if (!dashboard) {
            return;
        }

        // 1. Nút Làm mới dữ liệu trang
        var refreshBtn = document.getElementById('btnRefreshDashboard');
        if (refreshBtn) {
            refreshBtn.addEventListener('click', function () {
                refreshBtn.disabled = true;
                window.location.reload();
            });
        }

        // 2. Thanh chip/tab khu "Cần xử lý ngay"
        var tabButtons = Array.prototype.slice.call(dashboard.querySelectorAll('.mr-urgent-tab[data-urgent-target]'));
        var tabPanels = Array.prototype.slice.call(dashboard.querySelectorAll('.mr-urgent-panel[data-urgent-panel]'));

        function activateUrgentTab(tabKey) {
            if (!tabKey) {
                return;
            }

            tabButtons.forEach(function (btn) {
                var isMatch = btn.getAttribute('data-urgent-target') === tabKey;
                btn.classList.toggle('is-active', isMatch);
                btn.setAttribute('aria-selected', isMatch ? 'true' : 'false');
            });

            tabPanels.forEach(function (panel) {
                var isMatch = panel.getAttribute('data-urgent-panel') === tabKey;
                panel.classList.toggle('d-none', !isMatch);
            });
        }

        tabButtons.forEach(function (btn) {
            btn.addEventListener('click', function () {
                activateUrgentTab(btn.getAttribute('data-urgent-target'));
            });
        });

        // 3. Liên kết chéo từ đơn quá hạn nhận sang dòng tương ứng ở bảng "Yêu cầu hủy" (A2)
        var jumpLinks = Array.prototype.slice.call(dashboard.querySelectorAll('.js-jump-cancel-request'));
        jumpLinks.forEach(function (link) {
            link.addEventListener('click', function (ev) {
                ev.preventDefault();
                var orderId = link.getAttribute('data-order-id');
                activateUrgentTab('cancel-requests');

                var targetRow = document.getElementById('cancel-request-order-' + orderId);
                if (targetRow) {
                    targetRow.scrollIntoView({ behavior: 'smooth', block: 'center' });
                    targetRow.classList.remove('mr-row-highlight');
                    void targetRow.offsetWidth;
                    targetRow.classList.add('mr-row-highlight');
                }
            });
        });

        // 4. Hộp xác nhận "Duyệt hủy" (C2) — giữ nguyên endpoint POST /Admin/Orders/ProcessCancel/{id}
        var cancelModalEl = document.getElementById('approveCancelModal');
        var cancelForm = document.getElementById('approveCancelForm');
        if (cancelModalEl && cancelForm && window.bootstrap) {
            var cancelModal = new window.bootstrap.Modal(cancelModalEl);
            var codeEl = document.getElementById('modalCancelOrderCode');
            var customerEl = document.getElementById('modalCancelCustomerName');
            var vehicleEl = document.getElementById('modalCancelVehicle');
            var scheduleEl = document.getElementById('modalCancelSchedule');
            var policyNoteEl = document.getElementById('modalCancelPolicyNote');
            var adminNoteInput = document.getElementById('modalCancelAdminNote');

            var openCancelButtons = Array.prototype.slice.call(dashboard.querySelectorAll('.js-open-cancel-modal'));
            openCancelButtons.forEach(function (btn) {
                btn.addEventListener('click', function () {
                    var actionUrl = btn.getAttribute('data-action-url') || '';
                    var orderCode = btn.getAttribute('data-order-code') || '';
                    var customerName = btn.getAttribute('data-customer-name') || '';
                    var vehicleLabel = btn.getAttribute('data-vehicle-label') || '';
                    var scheduleText = btn.getAttribute('data-schedule') || '';
                    var isWithin24h = btn.getAttribute('data-within-24h') === 'true';

                    cancelForm.setAttribute('action', actionUrl);
                    if (codeEl) codeEl.textContent = orderCode;
                    if (customerEl) customerEl.textContent = customerName;
                    if (vehicleEl) vehicleEl.textContent = vehicleLabel;
                    if (scheduleEl) scheduleEl.textContent = scheduleText;
                    if (adminNoteInput) adminNoteInput.value = '';

                    if (policyNoteEl) {
                        policyNoteEl.textContent = isWithin24h
                            ? 'Lưu ý hủy sát giờ (< 24 giờ): đơn vẫn được hủy miễn phí, giải phóng ngay lịch xe và ghi nhận 1 lần hủy sát giờ vào hồ sơ khách.'
                            : 'Hủy sớm (≥ 24 giờ): đơn được hủy miễn phí, giải phóng ngay lịch xe cho khách khác đặt và không tính vi phạm.';
                    }

                    cancelModal.show();
                });
            });
        }

        // 5. Hộp xác nhận "Đánh dấu không đến" — giữ nguyên endpoint POST /Admin/Orders/MarkNoShow/{id}
        var noShowModalEl = document.getElementById('confirmNoShowModal');
        var noShowForm = document.getElementById('confirmNoShowForm');
        if (noShowModalEl && noShowForm && window.bootstrap) {
            var noShowModal = new window.bootstrap.Modal(noShowModalEl);
            var nsCodeEl = document.getElementById('modalNoShowOrderCode');
            var nsCustomerEl = document.getElementById('modalNoShowCustomerName');
            var nsVehicleEl = document.getElementById('modalNoShowVehicle');

            var openNoShowButtons = Array.prototype.slice.call(dashboard.querySelectorAll('.js-open-noshow-modal'));
            openNoShowButtons.forEach(function (btn) {
                btn.addEventListener('click', function () {
                    noShowForm.setAttribute('action', btn.getAttribute('data-action-url') || '');
                    if (nsCodeEl) nsCodeEl.textContent = btn.getAttribute('data-order-code') || '';
                    if (nsCustomerEl) nsCustomerEl.textContent = btn.getAttribute('data-customer-name') || '';
                    if (nsVehicleEl) nsVehicleEl.textContent = btn.getAttribute('data-vehicle-label') || '';
                    noShowModal.show();
                });
            });
        }
    });
})();
