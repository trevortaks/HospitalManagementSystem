// Search boxes and dependent lists that pick a record by name instead of its id.

const SEARCH_DELAY_MS = 300;

// <div data-search-pick="/url" data-min-length="2"> — searches once typing pauses, and
// puts the id of the chosen result in the hidden input that the form submits. What else the page needs to
// know about the choice (`data` in the result) is in that input's data-choice when it changes.
function startSearchPick(pick) {
    const input  = pick.querySelector('[role="combobox"]');
    const idInput = pick.querySelector('input[type="hidden"]');
    const list   = pick.querySelector('[role="listbox"]');
    const status = pick.querySelector('[role="status"]');
    const minLength = Number(pick.dataset.minLength);
    let timer, request, active = -1;

    // Lists that depend on the choice listen for this.
    const setId = (id, data) => {
        idInput.dataset.choice = data ?? '{}';
        if (idInput.value === id) return;
        idInput.value = id;
        idInput.dispatchEvent(new Event('change', { bubbles: true }));
    };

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
        setId(option.dataset.id, option.dataset.choice);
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
            option.dataset.choice = JSON.stringify(r.data ?? {});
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
        setId(''); // the text no longer names the chosen result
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
}
document.querySelectorAll('[data-search-pick]').forEach(startSearchPick);

// <select data-options-url="/url" data-depends-on="PatientId" data-empty="No … found."> — lists the
// choices that belong to the patient chosen in the same form.
document.querySelectorAll('select[data-options-url]').forEach(select => {
    const source = select.form.elements[select.dataset.dependsOn];
    let request;

    const show = (text, options = []) => {
        select.replaceChildren(new Option(text, ''), ...options.map(o => new Option(o.label, o.id)));
        select.disabled = options.length === 0;
    };

    const load = async wanted => {
        request?.abort();
        if (!source.value) return show('— Choose a patient first —');
        const current = request = new AbortController();
        show('Loading…');
        try {
            const response = await fetch(`${select.dataset.optionsUrl}?patientId=${encodeURIComponent(source.value)}`,
                { signal: current.signal, headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error(response.statusText);
            const options = await response.json();
            if (current.signal.aborted) return;
            show(options.length ? '— Select —' : select.dataset.empty, options);
            if (options.some(o => o.id === wanted)) select.value = wanted;
            else if (options.length === 1 && select.dataset.required) select.value = options[0].id;
        } catch {
            if (!current.signal.aborted) show('Could not load the list. Choose the patient again.');
        }
    };

    source.addEventListener('change', () => load());
    select.addEventListener('change', () => {
        const error = select.parentElement.querySelector('.pf-error');
        if (error) error.textContent = '';
    });
    load(select.dataset.selected);
});

// data-required="message" on either of the above: stop the form until something is chosen.
// Text in a search box that names nothing stops it too, or it would be left out without a word.
document.querySelectorAll('form').forEach(form => {
    if (!form.querySelector('[data-required], [data-search-pick]')) return;
    form.addEventListener('submit', e => {
        const missing = [...form.querySelectorAll('[data-required], [data-search-pick]')].filter(el => el.matches('select')
            ? !el.value
            : !el.querySelector('input[type="hidden"]').value && (el.dataset.required || el.querySelector('[role="combobox"]').value.trim()));
        missing.forEach(el => { el.parentElement.querySelector('.pf-error').textContent = el.dataset.required || 'Choose one from the list, or empty the box.'; });
        if (missing.length === 0) return;
        e.preventDefault();
        (missing[0].matches('select') ? missing[0] : missing[0].querySelector('[role="combobox"]')).focus();
    });
});
