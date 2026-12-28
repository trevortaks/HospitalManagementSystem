// Beds/WardDetail: fill the discharge dialog from the clicked bed.
document.getElementById('dischargeModal')?.addEventListener('show.bs.modal', function (e) {
    const btn = e.relatedTarget;
    document.getElementById('dischargeAllocationId').value = btn.dataset.allocationId;
    document.getElementById('dischargePatientName').textContent = btn.dataset.patient;
    document.getElementById('dischargeForm').action = '/beds/discharge/' + btn.dataset.allocationId;
});
