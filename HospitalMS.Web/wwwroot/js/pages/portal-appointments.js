// Portal/Appointments: load the doctor list the first time the booking modal opens.
document.getElementById('bookApptModal')?.addEventListener('show.bs.modal', () => {
    const sel = document.getElementById('doctorSelect');
    if (!sel || sel.options.length > 1) return; // already loaded
    const option = (value, text) => {
        const opt = document.createElement('option');
        opt.value = value;
        opt.textContent = text;
        return opt;
    };
    fetch('/portal/doctors')
        .then(r => r.json())
        .then(doctors => sel.replaceChildren(option('', 'Select a doctor…'), ...doctors.map(d => option(d.id, d.name))))
        .catch(() => sel.replaceChildren(option('', 'Failed to load doctors')));
});
