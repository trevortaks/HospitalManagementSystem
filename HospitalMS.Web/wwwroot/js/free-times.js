// <div data-free-times="/url"> in a booking form — lists the doctor's free times; choosing one fills in the form.
//
//   data-browser-time   the form's date field is in the reader's time zone, not the hospital's
//   data-doctor         the doctor, when the form has no DoctorUserId field
//   data-moving         the appointment being moved, whose own time counts as free
//   data-patient, data-minutes   the same for forms without those fields
//   [data-free-times-day]        the box's own date field; without it the day follows the form's date
document.querySelectorAll('[data-free-times]').forEach(box => {
    const form   = box.closest('form');
    const target = form.querySelector('[data-free-times-target]');
    const end    = form.querySelector('[data-range-end]');
    const day    = box.querySelector('[data-free-times-day]');
    const list   = box.querySelector('[data-free-times-list]');
    const status = box.querySelector('[role="status"]');
    let request, shown;

    const pad = n => String(n).padStart(2, '0');
    const inBrowserTime = at => {
        const d = new Date(at);
        return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
    };
    const dayName = date => new Date(`${date}T12:00`).toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
    const field = name => form.elements[name]?.value ?? '';
    const minutes = () => box.dataset.minutes || field('DurationMinutes')
        || (Date.parse(`${end?.value}Z`) - Date.parse(`${target.value}Z`)) / 60000;
    const wantedDay = () => day ? day.value : target.value.slice(0, 10);

    const button = (text, onClick) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'free-time';
        b.textContent = text;
        b.addEventListener('click', onClick);
        return b;
    };

    const mark = () => list.querySelectorAll('[data-value]').forEach(b =>
        b.setAttribute('aria-pressed', b.dataset.value === target.value));

    const fill = value => {
        target.value = value;
        target.dispatchEvent(new Event('input', { bubbles: true }));
        target.dispatchEvent(new Event('change', { bubbles: true }));
        mark();
    };

    const show = ({ hasWorkingHours, times }) => {
        const date = wantedDay();
        const free = times.map(t => box.dataset.browserTime ? inBrowserTime(t.at) : t.hospital);
        const today = free.filter(t => t.startsWith(date));
        if (!hasWorkingHours) {
            status.textContent = 'This doctor has no fixed hours. Enter any date and time.';
        } else if (today.length) {
            status.textContent = `Free on ${dayName(date)}:`;
        } else {
            const next = free.find(t => t > date);
            status.textContent = next ? `Nothing free on ${dayName(date)}. Next free day:` : `Nothing free on ${dayName(date)} or in the two weeks after it.`;
            if (next) return list.replaceChildren(button(dayName(next.slice(0, 10)), () => {
                if (day) { day.value = next.slice(0, 10); load(); } else fill(next);
            }));
        }
        list.replaceChildren(...today.map(value => {
            const b = button(value.slice(11), () => fill(value));
            b.dataset.value = value;
            return b;
        }));
        mark();
    };

    const load = async () => {
        const doctor = box.dataset.doctor || field('DoctorUserId');
        const query = new URLSearchParams({ doctorId: doctor, date: wantedDay(), durationMinutes: minutes() });
        const patient = box.dataset.patient || field('PatientId');
        if (patient) query.set('patientId', patient);
        if (box.dataset.moving) query.set('movingAppointmentId', box.dataset.moving);
        if (shown === query.toString()) return mark();
        shown = query.toString();

        request?.abort();
        list.replaceChildren();
        if (!doctor) return void (status.textContent = 'Choose a doctor to see free times.');
        if (!wantedDay() || !(minutes() >= 5)) return void (status.textContent = 'Choose a date and a length to see free times.');
        const current = request = new AbortController();
        status.textContent = 'Looking for free times…';
        try {
            const response = await fetch(`${box.dataset.freeTimes}?${query}`, { signal: current.signal, headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error(response.statusText);
            const result = await response.json();
            if (!current.signal.aborted) show(result);
        } catch {
            if (current.signal.aborted) return;
            shown = null; // so that the next change tries again
            status.textContent = 'Free times could not be loaded. You can still enter a time.';
        }
    };

    form.addEventListener('change', load);
    box.addEventListener('refresh', load);
    load();
});
