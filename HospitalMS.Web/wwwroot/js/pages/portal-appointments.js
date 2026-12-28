// Portal/Appointments: the reschedule and cancel dialogs act on the row whose button opened them,
// and a time is chosen from what the doctor has free.
const readerTime = utc => new Date(utc).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });

document.querySelectorAll('[data-time-pick]').forEach(pick => {
    const form   = pick.closest('form');
    const date   = pick.querySelector('[data-pick-date]');
    const chosen = pick.querySelector('input[name="ScheduledAtUtc"]');
    const times  = pick.querySelector('[data-pick-times]');
    const status = pick.querySelector('[data-pick-status]');
    const next   = pick.querySelector('[data-pick-next]');
    let request;

    // The booking form has its own fields; the reschedule dialog keeps the appointment's.
    const doctor   = () => form.elements.DoctorUserId?.value ?? form.dataset.doctorId;
    const query    = extra => new URLSearchParams({
        ...extra,
        duration: form.elements.DurationMinutes?.value ?? form.dataset.duration,
        ...(form.dataset.appointmentId && { exceptId: form.dataset.appointmentId })
    });

    const choose = button => {
        chosen.value = button?.dataset.utc ?? '';
        times.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', b === button));
        // Only for someone in another time zone; the hospital's time is on the button.
        const own = button && new Date(chosen.value).toTimeString().slice(0, 5);
        status.textContent = button && own !== button.textContent ? `That is ${readerTime(chosen.value)} where you are now.` : '';
    };

    const get = async url => {
        const response = await fetch(url, { signal: request.signal, headers: { Accept: 'application/json' } });
        const answer = await response.json();
        if (!response.ok) throw new Error(answer.message);
        return answer;
    };

    const load = async wanted => {
        request?.abort();
        const current = request = new AbortController();
        choose(null);
        times.replaceChildren();
        next.hidden = true;
        if (!doctor()) { status.textContent = 'Choose a doctor first.'; return; }
        if (!date.value) { status.textContent = 'Choose a date to see free times.'; return; }
        status.textContent = 'Loading free times…';
        try {
            const day = await get(`/portal/doctors/${doctor()}/times?${query({ date: date.value })}`);
            if (current.signal.aborted) return;
            times.replaceChildren(...day.times.map(t => {
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'slot-chip';
                button.textContent = t.label;
                button.dataset.utc = t.startUtc;
                button.setAttribute('aria-pressed', 'false');
                return button;
            }));
            status.textContent = day.note ?? '';
            if (wanted) {
                const button = [...times.children].find(b => Date.parse(b.dataset.utc) === Date.parse(wanted));
                if (button) choose(button);
            }
            if (day.times.length > 0) return;

            const days = await get(`/portal/doctors/${doctor()}/days?${query({ from: date.value })}`);
            const free = days.find(d => d.freeTimes > 0);
            if (current.signal.aborted || !free) return;
            next.dataset.date = free.date;
            next.textContent = `Next day with free times: ${new Date(`${free.date}T00:00Z`).toLocaleDateString(undefined, { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long' })}`;
            next.hidden = false;
        } catch (error) {
            if (!current.signal.aborted) status.textContent = error.message || 'The free times could not be loaded. Please try again.';
        }
    };

    times.addEventListener('click', e => { if (e.target.dataset.utc) choose(e.target); });
    next.addEventListener('click', () => { date.value = next.dataset.date; load(); date.focus(); });
    date.addEventListener('change', () => load());
    form.elements.DoctorUserId?.addEventListener('change', () => load());
    form.elements.DurationMinutes?.addEventListener('change', () => load());
    form.addEventListener('load-times', () => load());
    form.addEventListener('submit', e => {
        if (chosen.value) return;
        e.preventDefault();
        status.textContent = 'Choose one of the free times.';
        (times.querySelector('button') ?? date).focus();
    });

    // A refused booking comes back with the time that was asked for.
    const wanted = chosen.value;
    if (wanted) date.value = form.dataset.wantedDate;
    load(wanted);
});

['rescheduleModal', 'cancelModal'].forEach(id => {
    const modal = document.getElementById(id);
    modal.addEventListener('show.bs.modal', e => {
        const form = modal.querySelector('form');
        const { action, doctor, doctorId, duration, appointmentId, start } = e.relatedTarget.dataset;
        form.action = action;
        modal.querySelector('[data-doctor-name]').textContent = doctor;
        if (!doctorId) return;
        Object.assign(form.dataset, { doctorId, duration, appointmentId });
        modal.querySelector('[data-pick-date]').value = start;
        form.dispatchEvent(new Event('load-times'));
    });
});
