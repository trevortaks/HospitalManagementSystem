// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// The Content-Security-Policy (default-src 'self') blocks inline <script> blocks and
// on* attributes, so page behaviour lives here and is wired up through data attributes.

// <button data-confirm="Are you sure?"> — asks before submitting / following the click; an empty value does not ask.
document.addEventListener('click', e => {
    const el = e.target.closest('[data-confirm]');
    if (el?.dataset.confirm && !window.confirm(el.dataset.confirm)) {
        e.preventDefault();
        e.stopImmediatePropagation();
    }
}, true);

// <select data-autosubmit> / <input data-autosubmit> — submits its form on change.
document.querySelectorAll('[data-autosubmit]').forEach(el =>
    el.addEventListener('change', () => el.form.submit()));

// <div data-attention="/attention"> — the bell: loads the work that waits and the unread notifications, and again whenever it is opened.
document.querySelectorAll('[data-attention]').forEach(bell => {
    const button = bell.querySelector('button');
    const badge = bell.querySelector('.attention-badge');
    const dot = bell.querySelector('.attention-dot');
    const items = bell.querySelector('[data-attention-items]');
    const load = async () => {
        try {
            const response = await fetch(bell.dataset.attention);
            // Signed out meanwhile: the answer is the sign-in page.
            if (!response.ok || response.redirected) throw new Error();
            items.innerHTML = await response.text();
            const counts = items.querySelector('[data-attention-total]').dataset;
            const total = Number(counts.attentionTotal), unread = Number(counts.attentionUnread);
            badge.hidden = total === 0;
            badge.textContent = total > 99 ? '99+' : total;
            dot.hidden = unread === 0;
            const parts = [total && `Waiting for you: ${total}`, unread && `Unread notifications: ${unread}`].filter(Boolean);
            button.setAttribute('aria-label', parts.join('. ') || 'Notifications: nothing new');
        } catch {
            badge.hidden = dot.hidden = true;
            items.innerHTML = '<p class="attention-empty">This could not be loaded. Please try again later.</p>';
        }
    };
    load();
    button.addEventListener('show.bs.dropdown', load);
});

// <div class="tab-pane" data-load="/part-of-the-page"> — fetched when its tab is opened for the first time.
document.querySelectorAll('.tab-pane[data-load]').forEach(pane => {
    let loaded = false;
    document.querySelector(`[data-bs-target="#${pane.id}"]`)?.addEventListener('show.bs.tab', async () => {
        if (loaded) return;
        loaded = true;
        try {
            const response = await fetch(pane.dataset.load);
            // Signed out meanwhile: the answer is the sign-in page.
            if (!response.ok || response.redirected) throw new Error();
            pane.innerHTML = await response.text();
        } catch {
            loaded = false; // opening the tab again tries again
            pane.innerHTML = '<p class="p-4 text-center text-muted small mb-0" role="alert">This could not be loaded. Open the tab again to retry.</p>';
        }
    });
});

// <button data-print> — prints the page.
document.querySelectorAll('[data-print]').forEach(el =>
    el.addEventListener('click', () => window.print()));

// <input data-absolute-url value="/path"> — shows the full address, using the one the browser is on.
document.querySelectorAll('[data-absolute-url]').forEach(el => { el.value = new URL(el.value, location.origin).href; });

// <button data-copy="#input"> — copies that input; where the clipboard is unavailable (plain http) it is left selected.
document.querySelectorAll('[data-copy]').forEach(btn => btn.addEventListener('click', async () => {
    const input = document.querySelector(btn.dataset.copy);
    input.select();
    try {
        await navigator.clipboard.writeText(input.value);
        btn.textContent = 'Copied';
    } catch {
        btn.textContent = 'Press Ctrl+C';
    }
}));

// <time datetime="…Z" data-local data-shown="…"> — hospital time; someone in another time zone also gets their own.
document.querySelectorAll('time[data-local]').forEach(el => {
    const date = new Date(el.dateTime);
    if (new Date(date - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16) === el.dataset.shown) return;
    const own = document.createElement('span');
    own.className = 'own-time';
    own.textContent = `${date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })} your time`;
    el.append(own);
});

// <div class="modal" data-fill> — the button that opens it fills it: data-action goes to the form,
// data-<name> into the elements with data-from="<name>".
document.querySelectorAll('.modal[data-fill]').forEach(modal => modal.addEventListener('show.bs.modal', e => {
    const data = e.relatedTarget.dataset;
    modal.querySelector('form').action = data.action;
    modal.querySelectorAll('[data-from]').forEach(el => { el['value' in el ? 'value' : 'textContent'] = data[el.dataset.from] ?? ''; });
}));

// <div class="modal" data-open="true"> — opens with the page.
document.querySelectorAll('.modal[data-open="true"]').forEach(modal => bootstrap.Modal.getOrCreateInstance(modal).show());

// <div data-refresh="60"> — a board that other people change: loads it again every so many seconds,
// unless someone is in the middle of something.
const board = document.querySelector('[data-refresh]');
if (board) setInterval(() => {
    const busy = document.hidden || document.querySelector('.modal.show, .dropdown-menu.show')
        || document.activeElement?.matches('input, select, textarea');
    if (!busy) location.reload();
}, Number(board.dataset.refresh) * 1000);

// <form data-busy="Saving…"> — shows that text on the button while sending, and does not send twice.
// Listens on the document, so that a form's own checks can stop the submit first.
document.addEventListener('submit', e => {
    if (e.defaultPrevented || !e.target.dataset.busy) return;
    const button = e.submitter ?? e.target.querySelector('button:not([type="button"])');
    if (!button) return;
    button.disabled = true;
    button.textContent = e.target.dataset.busy;
});
// A page brought back by the Back button would still have its button disabled.
window.addEventListener('pageshow', e => { if (e.persisted) location.reload(); });

// Sidebar (Shared/_Layout): slides over on mobile, collapses on desktop and remembers it.
const dashBody = document.getElementById('dashBody');
if (dashBody) {
    const isMobile = () => window.innerWidth < 768;
    document.getElementById('sidebarToggle')?.addEventListener('click', () => {
        if (isMobile()) {
            dashBody.classList.toggle('sidebar-open');
        } else {
            localStorage.setItem('sidebarCollapsed', dashBody.classList.toggle('sidebar-collapsed'));
        }
    });
    document.getElementById('dashOverlay')?.addEventListener('click', () => dashBody.classList.remove('sidebar-open'));
    if (!isMobile() && localStorage.getItem('sidebarCollapsed') === 'true') {
        dashBody.classList.add('sidebar-collapsed');
    }
}

// Row menus sit in tables that clip whatever overflows them, so position them against the window.
document.querySelectorAll('.pt-actions-btn[data-bs-toggle="dropdown"]').forEach(el =>
    new bootstrap.Dropdown(el, { popperConfig: config => ({
        ...config,
        strategy: 'fixed',
        // A long menu may cover its button rather than run off the screen.
        modifiers: [...config.modifiers, { name: 'preventOverflow', options: { altAxis: true, tether: false } }]
    }) }));

// Success / error toasts rendered by Shared/_Layout from TempData.
document.querySelectorAll('.toast').forEach(el => bootstrap.Toast.getOrCreateInstance(el).show());

// Show / hide password (Auth/Login).
document.querySelectorAll('.password-toggle').forEach(btn => btn.addEventListener('click', () => {
    const input = btn.closest('.password-wrapper').querySelector('input');
    const show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    btn.querySelector('svg').innerHTML = show
        ? '<line x1="1" y1="1" x2="23" y2="23"/><path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94"/><path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19"/><path d="M6.53 6.53A10 10 0 0 0 5 10"/>'
        : '<path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/><circle cx="12" cy="12" r="3"/>';
}));

// Insurance claim status forms (Billing/InvoiceDetail): show the approved-amount field
// only for Approved/Paid and the rejection reason only for Rejected. Disabled inputs
// aren't submitted, so a rejection never carries an amount.
document.querySelectorAll('.claim-status-form').forEach(form => {
    const select = form.querySelector('.claim-status-select');
    const fields = [
        [form.querySelector('.claim-field--amount'), s => s === 'Approved' || s === 'Paid'],
        [form.querySelector('.claim-field--reason'), s => s === 'Rejected']
    ];
    const sync = () => fields.forEach(([field, applies]) => {
        const on = applies(select.value);
        const input = field.querySelector('input');
        field.hidden = !on;
        input.disabled = !on;
        input.required = on;
    });
    select.addEventListener('change', sync);
    sync();
});
