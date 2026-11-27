(() => {
    const form = document.querySelector('#extensionForm');
    if (form) form.due.addEventListener('input', () => {
        const minutes = (Date.parse(form.due.value + '+07:00') - Date.parse(form.dataset.start + '+07:00')) / 60000;
        document.querySelector('#extensionQuote').textContent = minutes > 0 ? 'Tiền thuê tăng dự kiến: ' + Math.max(0, Math.ceil(minutes / 1440) * Number(form.dataset.price) - Number(form.dataset.total)).toLocaleString('vi-VN') + ' đ. Chỉ áp dụng khi được duyệt.' : '';
    });
    const share = document.querySelector('#shareLocation');
    const button = share.querySelector('button');
    const output = share.querySelector('output');
    button.addEventListener('click', () => {
        if (!window.isSecureContext || !navigator.geolocation) { output.textContent = 'Cần HTTPS hoặc localhost và trình duyệt hỗ trợ vị trí.'; return; }
        button.disabled = true;
        output.textContent = 'Đang xin vị trí…';
        navigator.geolocation.getCurrentPosition(async ({coords}) => {
            try {
                const response = await fetch(share.action, {method:'POST', headers:{'Content-Type':'application/json', RequestVerificationToken:share.__RequestVerificationToken.value}, body:JSON.stringify({latitude:coords.latitude, longitude:coords.longitude, accuracy:coords.accuracy})});
                output.textContent = response.status === 204 ? 'Đã chia sẻ vị trí với cửa hàng.' : 'Không thể chia sẻ. Vui lòng kiểm tra phiên đăng nhập.';
            } catch { output.textContent = 'Không gửi được vị trí. Kiểm tra kết nối và thử lại.'; } finally { button.disabled = false; }
        }, () => { output.textContent = 'Chưa chia sẻ vị trí. Bạn vẫn có thể trả xe hoặc đề nghị gia hạn.'; button.disabled = false; }, {maximumAge:0, timeout:15000});
    });
})();
