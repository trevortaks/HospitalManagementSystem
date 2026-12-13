// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// The Content-Security-Policy (default-src 'self') blocks inline <script> blocks and
// on* attributes, so page behaviour lives here and is wired up through data attributes.

// <button data-confirm="Are you sure?"> — asks before submitting / following the click.
document.addEventListener('click', e => {
    const el = e.target.closest('[data-confirm]');
    if (el && !window.confirm(el.dataset.confirm)) {
        e.preventDefault();
        e.stopImmediatePropagation();
    }
}, true);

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

// ── Layout: sidebar ─────────────────────────────────────────────────────────
(() => {
    const body = document.getElementById('dashBody');
    if (!body) return;

    // Restore desktop collapse state
    if (window.innerWidth >= 768 && localStorage.getItem('sidebarCollapsed') === 'true') {
        body.classList.add('sidebar-collapsed');
    }

    document.addEventListener('click', e => {
        const el = e.target.closest('[data-action="toggle-sidebar"], [data-action="close-sidebar"]');
        if (!el) return;
        if (el.dataset.action === 'close-sidebar') {
            body.classList.remove('sidebar-open');
        } else if (window.innerWidth < 768) {
            body.classList.toggle('sidebar-open');
        } else {
            body.classList.toggle('sidebar-collapsed');
            localStorage.setItem('sidebarCollapsed', body.classList.contains('sidebar-collapsed'));
        }
    });
})();

// ── Layout: TempData toast notifications ────────────────────────────────────
if (window.bootstrap) {
    document.querySelectorAll('.toast-container .toast').forEach(el => bootstrap.Toast.getOrCreateInstance(el).show());
}

// <button data-action="print">
document.addEventListener('click', e => {
    if (e.target.closest('[data-action="print"]')) window.print();
});

// <select data-autosubmit> / <input type="checkbox" data-autosubmit> submit their form on change.
document.addEventListener('change', e => {
    const el = e.target.closest('[data-autosubmit]');
    if (el && el.form) el.form.requestSubmit ? el.form.requestSubmit() : el.form.submit();
});

// <button data-toggle-password="#inputId"> shows/hides a password field.
document.querySelectorAll('[data-toggle-password]').forEach(btn => {
    const input = document.querySelector(btn.dataset.togglePassword);
    const svg = btn.querySelector('svg');
    if (!input) return;
    const svgNs = 'http://www.w3.org/2000/svg';
    const draw = shapes => {
        if (!svg) return;
        svg.replaceChildren(...shapes.map(([tag, attrs]) => {
            const node = document.createElementNS(svgNs, tag);
            Object.entries(attrs).forEach(([k, v]) => node.setAttribute(k, v));
            return node;
        }));
    };
    const eye = [['path', { d: 'M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z' }], ['circle', { cx: 12, cy: 12, r: 3 }]];
    const eyeOff = [
        ['line', { x1: 1, y1: 1, x2: 23, y2: 23 }],
        ['path', { d: 'M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94' }],
        ['path', { d: 'M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19' }],
        ['path', { d: 'M6.53 6.53A10 10 0 0 0 5 10' }]
    ];
    btn.addEventListener('click', () => {
        const isHidden = input.type === 'password';
        input.type = isHidden ? 'text' : 'password';
        draw(isHidden ? eyeOff : eye);
    });
});

// Client-side search over table rows.
//   <input data-row-filter=".patient-row" data-filter-fields="name,mrn,email" data-filter-noun="patient">
// Rows carry lower-cased data-* values for each field. Optional elements: #searchClear, #noResults,
// #noResultsTerm, #footerCount and #searchResultCount (only shown while a query is active).
document.querySelectorAll('[data-row-filter]').forEach(input => {
    const rows = document.querySelectorAll(input.dataset.rowFilter);
    const fields = (input.dataset.filterFields || '').split(',').map(f => f.trim()).filter(Boolean);
    const noun = input.dataset.filterNoun || 'item';
    const plural = n => `${noun}${n === 1 ? '' : 's'}`;
    const clear = document.getElementById('searchClear');
    const noResults = document.getElementById('noResults');
    const noResultsTerm = document.getElementById('noResultsTerm');
    const footerCount = document.getElementById('footerCount');
    const resultCount = document.getElementById('searchResultCount');
    const total = rows.length;

    const run = () => {
        const term = input.value.trim();
        const q = term.toLowerCase();
        clear?.classList.toggle('d-none', q === '');
        let visible = 0;
        rows.forEach(row => {
            const match = !q || fields.some(f => (row.dataset[f] || '').includes(q));
            row.hidden = !match;
            if (match) visible++;
        });
        noResults?.classList.toggle('d-none', q === '' || visible > 0);
        if (noResultsTerm) noResultsTerm.textContent = `"${term}"`;
        if (resultCount) {
            resultCount.classList.toggle('d-none', q === '');
            resultCount.textContent = visible === 0 ? 'No results' : `${visible} of ${total} ${plural(total)}`;
        }
        if (footerCount) {
            const strong = document.createElement('strong');
            strong.textContent = visible;
            footerCount.replaceChildren('Showing ', strong, ` ${plural(visible)}`);
        }
    };

    input.addEventListener('input', run);
    clear?.addEventListener('click', () => { input.value = ''; run(); input.focus(); });
});

// Confirmation modal that posts a hidden form to a per-row URL.
//   trigger:  <button data-modal-post="#archiveModal" data-post-url="/patients/{id}/delete" data-name="…">
//   modal:    contains [data-modal-name] (filled with data-name) and [data-modal-confirm];
//             an optional textarea/input [data-modal-field="reason"] is posted as that field.
//   form:     the modal's data-form attribute names the hidden POST form (with antiforgery token).
document.addEventListener('click', e => {
    const trigger = e.target.closest('[data-modal-post]');
    if (!trigger || !window.bootstrap) return;
    const modalEl = document.querySelector(trigger.dataset.modalPost);
    if (!modalEl) return;
    modalEl.dataset.postUrl = trigger.dataset.postUrl;
    modalEl.querySelectorAll('[data-modal-name]').forEach(n => { n.textContent = trigger.dataset.name || ''; });
    modalEl.querySelectorAll('[data-modal-field]').forEach(f => { f.value = ''; });
    bootstrap.Modal.getOrCreateInstance(modalEl).show();
});

document.addEventListener('click', e => {
    const confirmBtn = e.target.closest('[data-modal-confirm]');
    if (!confirmBtn) return;
    const modalEl = confirmBtn.closest('.modal');
    const form = modalEl && document.querySelector(modalEl.dataset.form);
    if (!form || !modalEl.dataset.postUrl) return;
    form.action = modalEl.dataset.postUrl;
    form.querySelectorAll('[data-modal-copy]').forEach(n => n.remove());
    modalEl.querySelectorAll('[data-modal-field]').forEach(f => {
        const hidden = document.createElement('input');
        hidden.type = 'hidden';
        hidden.name = f.dataset.modalField;
        hidden.value = f.value;
        hidden.dataset.modalCopy = '';
        form.appendChild(hidden);
    });
    bootstrap.Modal.getInstance(modalEl)?.hide();
    form.submit();
});

// Record-vitals modal (Appointments list, nurse dashboard). The opening button carries
// data-appt-id, data-patient-name, data-return-url and data-existing-* values.
document.getElementById('vitalsModal')?.addEventListener('show.bs.modal', e => {
    const btn = e.relatedTarget;
    if (!btn) return;
    const form = document.getElementById('vitalsForm');
    document.getElementById('vitalsPatientName').textContent = btn.dataset.patientName || '';
    form.action = `/appointments/${encodeURIComponent(btn.dataset.apptId)}/vitals`;
    const returnInput = form.querySelector('input[name="returnUrl"]');
    returnInput.value = btn.dataset.returnUrl || returnInput.defaultValue || '/';
    const fields = { fHeight: 'existingHeight', fWeight: 'existingWeight', fTemp: 'existingTemp', fSbp: 'existingSbp',
                     fDbp: 'existingDbp', fHr: 'existingHr', fRr: 'existingRr', fSpo2: 'existingSpo2', fNotes: 'existingNotes' };
    Object.entries(fields).forEach(([id, key]) => {
        const el = document.getElementById(id);
        if (el) el.value = btn.dataset[key] || '';
    });
});

// Modals filled from the opening button: <div class="modal" data-fill-from-trigger>, with
//   [data-fill-text="patient"]   → textContent = button.dataset.patient
//   [data-fill-value="rxId"]     → value       = button.dataset.rxId
//   form[data-action-template="/beds/discharge/{allocationId}"] → action with {key} replaced
document.querySelectorAll('.modal[data-fill-from-trigger]').forEach(modalEl => {
    modalEl.addEventListener('show.bs.modal', e => {
        const data = e.relatedTarget?.dataset;
        if (!data) return;
        modalEl.querySelectorAll('[data-fill-text]').forEach(n => { n.textContent = data[n.dataset.fillText] ?? ''; });
        modalEl.querySelectorAll('[data-fill-value]').forEach(n => { n.value = data[n.dataset.fillValue] ?? ''; });
        modalEl.querySelectorAll('form[data-action-template]').forEach(f => {
            f.action = f.dataset.actionTemplate.replace(/\{(\w+)\}/g, (_, k) => encodeURIComponent(data[k] ?? ''));
        });
    });
});
