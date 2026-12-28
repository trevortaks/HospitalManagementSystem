// Settings: shows what time it is in the chosen zone, and offers the zone of this computer.
(() => {
    const form = document.querySelector('[data-time-zone-form]');
    if (!form) return;
    const select = form.querySelector('select');
    const preview = form.querySelector('[data-zone-preview]');
    const useOwn = form.querySelector('[data-use-browser-zone]');

    function show() {
        const zone = select.selectedOptions[0]?.dataset.zone;
        try {
            const now = new Date().toLocaleString('en-GB', { timeZone: zone, weekday: 'long', hour: '2-digit', minute: '2-digit' });
            preview.textContent = `Now in ${zone}: ${now}`;
        } catch {
            preview.textContent = ''; // this browser does not know the zone
        }
    }
    select.addEventListener('change', show);
    show();

    const own = Intl.DateTimeFormat().resolvedOptions().timeZone;
    const option = [...select.options].find(o => o.value && o.value === own);
    if (option && !option.selected) {
        useOwn.textContent = `Use this computer's zone (${own})`;
        useOwn.hidden = false;
        useOwn.addEventListener('click', () => { option.selected = true; show(); select.focus(); });
    }
})();
