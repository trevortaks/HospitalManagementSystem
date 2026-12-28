// Appointments/Create and Edit: start, end and the doctor's free times.
// Everything is hospital time as it reads on the wall, so the browser's own time zone never plays a part.
document.querySelectorAll('[data-time-range]').forEach(range => {
    const form   = range.closest('form');
    const start  = range.querySelector('[data-range-start]');
    const end    = range.querySelector('[data-range-end]');
    const hint   = range.querySelector('[data-range-hint]');
    const label  = range.querySelector('[data-slot-date]');
    const times  = range.querySelector('[data-slot-times]');
    const status = range.querySelector('[data-slot-status]');
    const doctor = form.elements.DoctorUserId;
    const patient = form.elements.PatientId;
    const MINUTE = 60000;
    const read   = input => input.value ? Date.parse(`${input.value}Z`) : NaN;
    const write  = (input, time) => { input.value = new Date(time).toISOString().slice(0, 16); };
    let length   = read(end) - read(start);
    let request, shown;

    const describe = () => {
        const from = read(start), to = read(end);
        hint.textContent = Number.isNaN(from) || Number.isNaN(to) ? ''
            : to <= from ? 'The end time must be after the start time.' : `${(to - from) / MINUTE} minutes`;
        label.textContent = Number.isNaN(from) ? '' : new Date(from).toLocaleDateString(undefined,
            { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
        times.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', b.dataset.start === start.value));
    };

    const load = async () => {
        describe();
        const date = start.value.slice(0, 10), minutes = (read(end) - read(start)) / MINUTE;
        if (!doctor.value) { shown = ''; times.replaceChildren(); status.textContent = 'Choose a doctor to see free times.'; return; }
        if (!date || !(minutes > 0)) return;
        const query = new URLSearchParams({ doctorId: doctor.value, date, duration: minutes });
        if (patient?.value) query.set('patientId', patient.value);
        if (range.dataset.except) query.set('exceptId', range.dataset.except);
        if (shown === query.toString()) return;
        shown = query.toString();
        request?.abort();
        const current = request = new AbortController();
        times.replaceChildren();
        status.textContent = 'Loading free times…';
        try {
            const response = await fetch(`/appointments/free-times?${query}`, { signal: current.signal, headers: { Accept: 'application/json' } });
            const day = await response.json();
            if (current.signal.aborted) return;
            if (!response.ok) { status.textContent = day.message; return; }
            times.replaceChildren(...day.times.map(t => {
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'slot-chip';
                button.textContent = t.label;
                button.dataset.start = `${date}T${t.label}`;
                return button;
            }));
            status.textContent = day.note ?? (day.hasHours ? '' : 'No working hours are set for this doctor. You can type any other time.');
            describe();
        } catch {
            if (!current.signal.aborted) { shown = ''; status.textContent = 'The free times could not be loaded. You can still type a time.'; }
        }
    };

    const move = to => { write(start, to); if (length > 0) write(end, to + length); load(); };

    times.addEventListener('click', e => { if (e.target.dataset.start) move(Date.parse(`${e.target.dataset.start}Z`)); });
    range.querySelectorAll('[data-day]').forEach(b => b.addEventListener('click', () => {
        if (start.value) move(read(start) + Number(b.dataset.day) * 1440 * MINUTE);
    }));
    start.addEventListener('change', () => { if (!Number.isNaN(read(start))) move(read(start)); });
    end.addEventListener('change', () => {
        const next = read(end) - read(start);
        if (next > 0) length = next;
        load();
    });
    doctor.addEventListener('change', load);
    patient?.addEventListener('change', load);
    load();
});
