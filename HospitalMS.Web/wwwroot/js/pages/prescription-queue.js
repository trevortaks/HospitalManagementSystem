// Prescriptions/Queue: fill the dispense dialog from the clicked prescription.
const dispenseModal = document.getElementById('dispenseModal');
dispenseModal?.addEventListener('show.bs.modal', e => {
    const btn = e.relatedTarget;
    document.getElementById('modalRxId').value      = btn.dataset.rxId;
    document.getElementById('modalMedLabel').textContent = btn.dataset.rxLabel;
    document.getElementById('modalPatient').textContent  = btn.dataset.patient;
    document.getElementById('dispenseForm').action  =
        `/prescriptions/${btn.dataset.rxId}/dispense`;
});
