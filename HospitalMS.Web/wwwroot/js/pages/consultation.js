// AppointmentOrders/Index: placing an order or completing the visit leaves the page, so save unsaved notes first.
const notesForm = document.getElementById('notesForm');
if (notesForm) {
    let dirty = false;
    let saving = false;
    notesForm.addEventListener('input', () => { dirty = true; });
    notesForm.addEventListener('submit', () => { dirty = false; });
    window.addEventListener('beforeunload', e => { if (dirty) e.preventDefault(); });

    document.querySelectorAll('[data-order-form]').forEach(form => form.addEventListener('submit', async e => {
        if (!dirty || e.defaultPrevented) return; // search-pick.js, which comes first, stops an order without a medication
        e.preventDefault();
        if (saving) return;
        saving = true;
        try {
            const response = await fetch(notesForm.action, {
                method: 'POST',
                headers: { 'X-Requested-With': 'fetch' },
                body: new FormData(notesForm)
            });
            if (response.status !== 204) throw new Error();
            dirty = false;
            form.submit();
        } catch {
            saving = false;
            window.alert('Your notes could not be saved, so nothing else was done. Please try again.');
        }
    }));
}
