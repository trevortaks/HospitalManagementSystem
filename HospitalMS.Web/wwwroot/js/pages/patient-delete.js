// Delete-patient dialog (Patients/Index, Patients/Edit).
let pendingDeleteId = null;
const deleteModal = new bootstrap.Modal(document.getElementById('deleteModal'));

document.querySelectorAll('[data-delete-patient]').forEach(btn => btn.addEventListener('click', () => {
    pendingDeleteId = btn.dataset.deletePatient;
    document.getElementById('deletePatientName').textContent = btn.dataset.patientName;
    deleteModal.show();
}));

document.getElementById('confirmDeleteBtn').addEventListener('click', () => {
    if (!pendingDeleteId) return;
    const form = document.getElementById('deleteForm');
    form.action = `/patients/${pendingDeleteId}/delete`;
    deleteModal.hide();
    form.submit();
});
