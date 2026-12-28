// Prescriptions/Create: warn when a controlled medication is selected.
const medSelect = document.getElementById('medSelect');
const controlledAlert = document.getElementById('controlledAlert');
medSelect?.addEventListener('change', () => {
    const opt = medSelect.selectedOptions[0];
    controlledAlert.classList.toggle('d-none', opt?.dataset.controlled !== 'true');
});
