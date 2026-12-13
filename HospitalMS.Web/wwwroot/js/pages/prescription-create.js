// Prescriptions/Create: warn when a controlled medication is selected.
(() => {
    const medSelect = document.getElementById('medSelect');
    const alertBox = document.getElementById('controlledAlert');
    if (!medSelect || !alertBox) return;
    const sync = () => alertBox.classList.toggle('d-none', medSelect.selectedOptions[0]?.dataset.controlled !== 'true');
    medSelect.addEventListener('change', sync);
    sync();
})();
