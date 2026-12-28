// Inpatients: the dialog for a dose. Only a dose on the schedule can be refused or withheld, and that needs a remark.
const doseModal = document.getElementById('doseModal');
if (doseModal) {
    const status = document.getElementById('doseStatus');
    const remark = document.getElementById('doseRemark');
    const sync = () => {
        remark.required = status.value !== 'Given';
        document.getElementById('remarkRequired').hidden = !remark.required;
    };
    status.addEventListener('change', sync);
    doseModal.addEventListener('show.bs.modal', e => {
        const scheduled = !!e.relatedTarget.dataset.due;
        status.querySelectorAll('[data-scheduled]').forEach(o => { o.hidden = o.disabled = !scheduled; });
        status.value = 'Given';
        remark.value = '';
        document.getElementById('happenedAt').value = '';
        sync();
    });
}
