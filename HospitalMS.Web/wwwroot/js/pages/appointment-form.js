// Appointments/Create and Edit: the start / end times.

// Start and end: moving the start keeps the length, and the hint shows length and local time.
document.querySelectorAll('[data-time-range]').forEach(range => {
    const start = range.querySelector('[data-range-start]');
    const end   = range.querySelector('[data-range-end]');
    const hint  = range.querySelector('[data-range-hint]');
    const MINUTE = 60000;
    const read  = input => input.value ? Date.parse(`${input.value}Z`) : NaN;
    let length  = read(end) - read(start);

    const describe = () => {
        const from = read(start), to = read(end);
        if (Number.isNaN(from) || Number.isNaN(to)) { hint.textContent = ''; return; }
        if (to <= from) { hint.textContent = 'The end time must be after the start time.'; return; }
        const local = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
        const zone  = Intl.DateTimeFormat().resolvedOptions().timeZone;
        hint.textContent = `${(to - from) / MINUTE} minutes · ${local.formatRange(from, to)} your time (${zone})`;
    };

    start.addEventListener('change', () => {
        const from = read(start);
        if (!Number.isNaN(from) && length > 0) end.value = new Date(from + length).toISOString().slice(0, 16);
        describe();
    });
    end.addEventListener('change', () => {
        const next = read(end) - read(start);
        if (next > 0) length = next;
        describe();
    });
    describe();
});
