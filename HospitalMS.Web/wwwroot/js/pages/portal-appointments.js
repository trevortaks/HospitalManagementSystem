// Portal/Appointments: the reschedule and cancel dialogs act on the row whose button opened them.
['rescheduleModal', 'cancelModal'].forEach(id => {
    const modal = document.getElementById(id);
    modal.addEventListener('show.bs.modal', e => {
        modal.querySelector('form').action = e.relatedTarget.dataset.action;
        modal.querySelector('[data-doctor-name]').textContent = e.relatedTarget.dataset.doctor;

        const free = modal.querySelector('[data-free-times]');
        if (!free) return;
        const { id: moving, doctorId, minutes } = e.relatedTarget.dataset;
        Object.assign(free.dataset, { moving, doctor: doctorId, minutes });
        free.dispatchEvent(new Event('refresh'));
    });
});

// A refused booking, or a doctor chosen in the directory, comes back with the form open.
const booking = document.getElementById('bookApptModal');
if (booking.dataset.open) bootstrap.Modal.getOrCreateInstance(booking).show();
