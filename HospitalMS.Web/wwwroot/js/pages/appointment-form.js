// Appointments/Create and Edit: patient and doctor search boxes, and the start / end times.

const SEARCH_DELAY_MS = 300;

// <div data-search-pick="/url" data-min-length="2"> — searches once typing pauses, and
// puts the id of the chosen result in the hidden input that the form submits.
document.querySelectorAll('[data-search-pick]').forEach(pick => {
    const input  = pick.querySelector('[role="combobox"]');
    const idInput = pick.querySelector('input[type="hidden"]');
    const list   = pick.querySelector('[role="listbox"]');
    const status = pick.querySelector('[role="status"]');
    const minLength = Number(pick.dataset.minLength);
    let timer, request, active = -1;

    const close = () => {
        clearTimeout(timer);
        request?.abort();
        list.hidden = status.hidden = true;
        active = -1;
        input.setAttribute('aria-expanded', 'false');
        input.removeAttribute('aria-activedescendant');
    };

    const showStatus = text => {
        close();
        status.textContent = text;
        status.hidden = false;
    };

    const setActive = index => {
        const options = [...list.children];
        active = (index + options.length) % options.length;
        options.forEach((o, i) => o.setAttribute('aria-selected', i === active));
        options[active].scrollIntoView({ block: 'nearest' });
        input.setAttribute('aria-activedescendant', options[active].id);
    };

    const choose = option => {
        input.value = option.dataset.label;
        idInput.value = option.dataset.id;
        pick.parentElement.querySelector('.pf-error').textContent = '';
        close();
    };

    const showResults = results => {
        if (results.length === 0) return showStatus('No matches found.');
        status.hidden = true;
        active = -1;
        input.removeAttribute('aria-activedescendant');
        list.replaceChildren(...results.map((r, i) => {
            const option = document.createElement('li');
            option.id = `${list.id}-${i}`;
            option.className = 'search-pick-option';
            option.setAttribute('role', 'option');
            option.setAttribute('aria-selected', 'false');
            option.dataset.id = r.id;
            option.dataset.label = option.textContent = r.label;
            if (r.detail) {
                const detail = document.createElement('small');
                detail.textContent = r.detail;
                option.append(detail);
            }
            return option;
        }));
        list.hidden = false;
        input.setAttribute('aria-expanded', 'true');
    };

    const search = async () => {
        // Dropping the previous request keeps a slow, older answer from replacing a newer one.
        request?.abort();
        const current = request = new AbortController();
        try {
            const response = await fetch(`${pick.dataset.searchPick}?q=${encodeURIComponent(input.value.trim())}`,
                { signal: current.signal, headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error(response.statusText);
            const results = await response.json();
            if (!current.signal.aborted) showResults(results);
        } catch {
            if (!current.signal.aborted) showStatus('Search failed. Please try again.');
        }
    };

    const queueSearch = delay => {
        clearTimeout(timer);
        request?.abort();
        if (input.value.trim().length < minLength) return close();
        timer = setTimeout(search, delay);
    };

    input.addEventListener('input', () => {
        idInput.value = ''; // the text no longer names the chosen result
        queueSearch(SEARCH_DELAY_MS);
    });
    input.addEventListener('focus', () => { if (!idInput.value) queueSearch(0); });
    input.addEventListener('blur', close);

    input.addEventListener('keydown', e => {
        if (e.key === 'Escape') return close();
        if (list.hidden) return;
        if (e.key === 'ArrowDown') { e.preventDefault(); setActive(active + 1); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(active < 0 ? -1 : active - 1); }
        else if (e.key === 'Enter' && active >= 0) { e.preventDefault(); choose(list.children[active]); }
    });

    // Keep focus in the input, so blur does not close the list before the click lands.
    list.addEventListener('mousedown', e => e.preventDefault());
    list.addEventListener('click', e => {
        const option = e.target.closest('[role="option"]');
        if (option) choose(option);
    });
});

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
