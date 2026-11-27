(() => {
    const notices = document.querySelector('#chatRentalNotices');
    const toggle = document.querySelector('#mrChatToggleBtn');
    const badge = document.createElement('span');
    badge.className = 'badge rounded-pill bg-danger ms-1';
    toggle.append(badge);
    const updateBadge = () => {
        const count = notices.querySelectorAll('a').length;
        badge.hidden = !count;
        badge.textContent = String(count);
        toggle.setAttribute('aria-label', count ? `Mở trợ lý: ${count} lời nhắc trả xe` : 'Mở trợ lý tư vấn thuê xe');
    };
    updateBadge();
    const refresh = async () => {
        if (document.hidden) return;
        try {
            const response = await fetch(notices.dataset.url, {redirect:'error', cache:'no-store'});
            if (!response.ok) return;
            const documentFragment = new DOMParser().parseFromString(await response.text(), 'text/html');
            notices.replaceChildren(...documentFragment.body.children);
            updateBadge();
        } catch { /* Keep the last notice while disconnected. */ }
    };
    setInterval(refresh, 60000);
    document.addEventListener('visibilitychange', refresh);
})();
