// <select data-options-for="PatientId">: offer only the options whose data-patient-id
// matches the patient chosen in the select with that id.
document.querySelectorAll('select[data-options-for]').forEach(select => {
    const patient = document.getElementById(select.dataset.optionsFor);
    const options = [...select.querySelectorAll('option[data-patient-id]')];
    const sync = () => {
        const chosen = select.value;
        options.forEach(o => o.remove());
        const matching = options.filter(o => o.dataset.patientId === patient.value);
        select.append(...matching);
        select.value = matching.some(o => o.value === chosen) ? chosen : '';
    };
    patient.addEventListener('change', sync);
    sync();
});
