// Vitals dialogs: turn a value red, with a hint, when it is outside the patient's normal range.
// The form's data-vital-ranges comes from VitalRanges.cs. This only warns; it never blocks saving.
function checkVitals(form) {
    var ranges = JSON.parse(form.dataset.vitalRanges || '{}');
    var hints = new Map();

    Object.keys(ranges).forEach(function (name) {
        var input = form.elements[name];
        if (!input) return;
        var low = ranges[name][0], high = ranges[name][1];
        var value = input.valueAsNumber; // NaN when empty
        var state = value > high ? 'High' : value < low ? 'Low' : '';
        input.classList.toggle('vital-abnormal', state !== '');

        // Systolic and diastolic share one column, so they share one hint.
        var column = input.closest('[class*="col-"]');
        if (!hints.has(column)) hints.set(column, []);
        if (state) {
            var label = input.closest('.input-group') ? input.placeholder + ' ' + state.toLowerCase() : state;
            hints.get(column).push(label + ' (normal ' + low + '\u2013' + high + ')');
        }
    });

    hints.forEach(function (messages, column) {
        var hint = column.querySelector('.vital-hint');
        if (!hint) {
            hint = document.createElement('div');
            hint.className = 'vital-hint';
            hint.setAttribute('role', 'status');
            column.appendChild(hint);
        }
        hint.textContent = messages.join(', ');
    });
}

document.querySelectorAll('#vitalsForm, form[data-vital-ranges]').forEach(function (form) {
    form.addEventListener('input', function () { checkVitals(form); });
    checkVitals(form);
});

// Pre-consult dialog (Shared/_VisitDialogs): fill it from the clicked appointment.
document.getElementById('vitalsModal')?.addEventListener('show.bs.modal', function (e) {
    var btn = e.relatedTarget;
    var apptId   = btn.dataset.apptId;
    var name     = btn.dataset.patientName;

    document.getElementById('vitalsPatientName').textContent = name;
    document.getElementById('vitalsForm').action = '/appointments/' + apptId + '/vitals';

    document.getElementById('fHeight').value  = btn.dataset.existingHeight  || '';
    document.getElementById('fWeight').value  = btn.dataset.existingWeight  || '';
    document.getElementById('fTemp').value    = btn.dataset.existingTemp    || '';
    document.getElementById('fSbp').value     = btn.dataset.existingSbp     || '';
    document.getElementById('fDbp').value     = btn.dataset.existingDbp     || '';
    document.getElementById('fHr').value      = btn.dataset.existingHr      || '';
    document.getElementById('fRr').value      = btn.dataset.existingRr      || '';
    document.getElementById('fSpo2').value    = btn.dataset.existingSpo2    || '';
    document.getElementById('fNotes').value   = btn.dataset.existingNotes   || '';

    var form = document.getElementById('vitalsForm');
    form.dataset.vitalRanges = btn.dataset.vitalRanges;
    checkVitals(form);
});
