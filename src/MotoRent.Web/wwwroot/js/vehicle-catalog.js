(() => {
    const form = document.querySelector('#catalogFilters');
    const slots = [...document.querySelectorAll('[data-slot]')].map(slot => {
        const prefix = slot.dataset.slot;
        const get = suffix => document.getElementById(prefix + suffix);
        return { picker: get('Picker'), date: get('Date'), time: get('Time'), value: get(''), error: get('Error') };
    });
    function isoDate(text) {
        const parts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(text);
        if (!parts) return '';
        const iso = `${parts[3]}-${parts[2]}-${parts[1]}`;
        const parsed = new Date(iso + 'T00:00:00Z');
        return Number.isFinite(parsed.getTime()) && parsed.toISOString().startsWith(iso) ? iso : '';
    }
    function validate() {
        const earliest = new Date(Date.now() + (7 * 60 + 30) * 60000).toISOString();
        const any = slots.some(slot => slot.date.value || slot.time.value);
        slots.forEach((slot, index) => {
            const {date, time, value, error} = slot;
            const iso = isoDate(date.value);
            slot.picker.min = (index && isoDate(slots[0].date.value)) || earliest.slice(0,10);
            slot.picker.value = iso;
            value.value = iso && time.value ? `${iso}T${time.value}` : '';
            let message = '';
            if (date.value && !iso) message = 'Ngày không hợp lệ. Nhập theo dạng dd/mm/yyyy.';
            else if (any && !value.value) message = 'Vui lòng chọn đủ ngày và giờ.';
            else if (!index && any && value.value + ':00.000Z' < earliest) message = 'Giờ nhận phải cách hiện tại ít nhất 30 phút.';
            else if (index && value.value && slots[0].value.value && Date.parse(value.value + '+07:00') - Date.parse(slots[0].value.value + '+07:00') < 3600000) message = 'Giờ trả phải sau giờ nhận ít nhất 1 giờ.';
            error.textContent = message;
            date.setAttribute('aria-invalid', String(!!message));
        });
        const valid = !slots.some(slot => slot.error.textContent);
        if (valid) {
            document.querySelectorAll('.catalog-grid .mr-card a[href]').forEach(link => {
                const url = new URL(link.href);
                if (!/\/(Vehicles\/Details|Booking\/Create)/i.test(url.pathname)) return;
                slots.forEach(slot => {
                    const key = slot.value.name.charAt(0).toLowerCase() + slot.value.name.slice(1);
                    if (slot.value.value) url.searchParams.set(key, slot.value.value);
                    else url.searchParams.delete(key);
                });
                link.href = url;
            });
        }
        return valid;
    }
    slots.forEach(slot => {
        slot.picker.addEventListener('click', () => slot.picker.showPicker?.());
        slot.picker.addEventListener('change', () => {
            slot.date.value = slot.picker.value.split('-').reverse().join('/');
            validate();
        });
        slot.date.addEventListener('input', () => {
            if (/^\d{8}$/.test(slot.date.value)) slot.date.value = slot.date.value.replace(/^(\d{2})(\d{2})(\d{4})$/, '$1/$2/$3');
        });
    });
    slots.forEach(slot => [slot.date, slot.time].forEach(control => control.addEventListener('input', validate)));
    form.addEventListener('submit', event => { if (!validate()) { event.preventDefault(); slots.find(slot => slot.error.textContent).date.focus(); } });
    document.querySelectorAll('[data-type]').forEach(button => button.addEventListener('click', () => {
        document.querySelector('#catalogVehicleTypeId').value = button.dataset.type;
        form.requestSubmit();
    }));
    const fab = document.querySelector('.mr-chat-fab');
    const actions = [...document.querySelectorAll('.catalog-grid .mr-card a.btn')];
    let pending = false;
    function clearCardActions() {
        pending = false;
        if (!fab || !document.querySelector('#mrChatPanel.d-none')) return;
        const box = fab.getBoundingClientRect();
        let bottom = window.innerHeight - 16;
        const rows = actions.map(link => link.getBoundingClientRect()).filter(rect => rect.right > box.left && rect.left < box.right).sort((first, second) => second.top - first.top);
        for (const row of rows) {
            if (row.top < bottom + 4 && row.bottom > bottom - box.height - 4) bottom = row.top - 6;
        }
        fab.style.bottom = `${window.innerHeight - bottom}px`;
    }
    function schedule() { if (!pending) {pending = true; requestAnimationFrame(clearCardActions);} }
    window.addEventListener('scroll', schedule, {passive:true});
    window.addEventListener('resize', schedule);
    window.addEventListener('load', schedule);
    schedule();
    validate();
})();

