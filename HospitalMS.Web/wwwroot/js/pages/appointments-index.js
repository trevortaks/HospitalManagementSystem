// Appointments/Index: search, status filter and the cancel dialog.
const rows  = document.querySelectorAll('.appt-row');
const searchInput = document.getElementById('apptSearch');
const searchClear = document.getElementById('searchClear');
const noResults   = document.getElementById('noResults');
const noResultsTerm = document.getElementById('noResultsTerm');
const footerCount = document.getElementById('footerCount');
const statusSel   = document.getElementById('statusFilter');

function filterTable() {
    const q = (searchInput?.value ?? '').trim().toLowerCase();
    const s = statusSel?.value.toLowerCase() ?? '';
    if (searchClear) searchClear.classList.toggle('d-none', q === '');
    let visible = 0;
    rows.forEach(row => {
        const matchQ = !q || row.dataset.patient.includes(q) || row.dataset.doctor.includes(q);
        const matchS = !s || row.dataset.status === s;
        const show = matchQ && matchS;
        row.style.display = show ? '' : 'none';
        if (show) visible++;
    });
    if (noResults) noResults.classList.toggle('d-none', visible > 0);
    if (noResultsTerm) noResultsTerm.textContent = `"${searchInput?.value.trim()}"`;
    if (footerCount) footerCount.innerHTML = `Showing <strong>${visible}</strong> appointment${visible === 1 ? '' : 's'}`;
}

searchInput?.addEventListener('input', filterTable);
searchClear?.addEventListener('click', () => { if (searchInput) { searchInput.value = ''; filterTable(); searchInput.focus(); } });
statusSel?.addEventListener('change', filterTable);

// Cancel modal
let pendingCancelId = null;
const cancelModal = new bootstrap.Modal(document.getElementById('cancelModal'));

document.querySelectorAll('[data-cancel-appt]').forEach(btn => btn.addEventListener('click', () => {
    pendingCancelId = btn.dataset.cancelAppt;
    document.getElementById('cancelPatientName').textContent = btn.dataset.patientName;
    cancelModal.show();
}));

document.getElementById('confirmCancelBtn')?.addEventListener('click', () => {
    if (!pendingCancelId) return;
    const form = document.getElementById('cancelForm');
    const reason = document.getElementById('cancelReason').value;
    form.action = `/appointments/${pendingCancelId}/cancel`;

    const input = document.createElement('input');
    input.type = 'hidden'; input.name = 'reason'; input.value = reason;
    form.appendChild(input);

    cancelModal.hide();
    form.submit();
});
