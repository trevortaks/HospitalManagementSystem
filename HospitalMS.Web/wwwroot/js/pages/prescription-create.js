// Prescriptions/Create and AppointmentOrders/Index: warn when a controlled medication is chosen.
document.querySelector('input[name="MedicationId" i]')?.addEventListener('change', e =>
    document.getElementById('controlledAlert').classList.toggle('d-none', !JSON.parse(e.target.dataset.choice).controlled));
