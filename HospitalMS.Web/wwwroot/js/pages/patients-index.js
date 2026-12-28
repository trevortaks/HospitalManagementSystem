// Patients/Index: search box.
const searchInput   = document.getElementById('patientSearch');
const searchClear   = document.getElementById('searchClear');
const resultCount   = document.getElementById('searchResultCount');
const noResults     = document.getElementById('noResults');
const noResultsTerm = document.getElementById('noResultsTerm');
const footerCount   = document.getElementById('footerCount');
const rows          = document.querySelectorAll('.patient-row');
const total         = rows.length;

function filterTable() {
    const q = searchInput.value.trim().toLowerCase();
    searchClear.classList.toggle('d-none', q === '');

    let visible = 0;
    rows.forEach(row => {
        const match = !q
            || row.dataset.name.includes(q)
            || row.dataset.mrn.includes(q)
            || row.dataset.email.includes(q);
        row.style.display = match ? '' : 'none';
        if (match) visible++;
    });

    const hasQuery = q !== '';
    noResults.classList.toggle('d-none', !hasQuery || visible > 0);
    resultCount.classList.toggle('d-none', !hasQuery);
    if (hasQuery) {
        noResultsTerm.textContent = `"${searchInput.value.trim()}"`;
        resultCount.textContent = visible === 0
            ? 'No results'
            : `${visible} of ${total} patient${total === 1 ? '' : 's'}`;
    }
    if (footerCount) {
        const shown = hasQuery ? visible : total;
        footerCount.innerHTML = `Showing <strong>${shown}</strong> patient${shown === 1 ? '' : 's'}`;
    }
}

searchInput?.addEventListener('input', filterTable);
searchClear?.addEventListener('click', () => { searchInput.value = ''; filterTable(); searchInput.focus(); });
