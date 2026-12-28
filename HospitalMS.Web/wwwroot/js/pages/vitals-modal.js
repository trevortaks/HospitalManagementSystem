// Vitals dialog (Dashboard/NurseIndex, Appointments/Index): fill it from the clicked appointment.
document.getElementById('vitalsModal')?.addEventListener('show.bs.modal', function (e) {
    var btn = e.relatedTarget;
    var apptId   = btn.dataset.apptId;
    var name     = btn.dataset.patientName;

    document.getElementById('vitalsPatientName').textContent = name;
    document.getElementById('vitalsForm').action = '/appointments/' + apptId + '/vitals';
    // Without data-return-url the page's own default stays in place.
    if (btn.dataset.returnUrl) document.querySelector('#vitalsForm input[name="returnUrl"]').value = btn.dataset.returnUrl;

    document.getElementById('fHeight').value  = btn.dataset.existingHeight  || '';
    document.getElementById('fWeight').value  = btn.dataset.existingWeight  || '';
    document.getElementById('fTemp').value    = btn.dataset.existingTemp    || '';
    document.getElementById('fSbp').value     = btn.dataset.existingSbp     || '';
    document.getElementById('fDbp').value     = btn.dataset.existingDbp     || '';
    document.getElementById('fHr').value      = btn.dataset.existingHr      || '';
    document.getElementById('fRr').value      = btn.dataset.existingRr      || '';
    document.getElementById('fSpo2').value    = btn.dataset.existingSpo2    || '';
    document.getElementById('fNotes').value   = btn.dataset.existingNotes   || '';
});
