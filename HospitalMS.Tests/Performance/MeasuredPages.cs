namespace HospitalMS.Tests.Performance;

/// <summary>The pages that people use most, or that show records of which there are more every day.</summary>
public static class MeasuredPages
{
    public static IEnumerable<(string User, string Name, string Url)> Of(SyntheticHospital h) =>
    [
        ("admin", "Admin dashboard", "/dashboard"),
        ("admin", "Patient with a long history", $"/patients/{h.Regular.Id}"),
        ("admin", "Doctors", "/doctors"),
        ("admin", "A busy doctor", $"/doctors/{h.Doctor.Id}"),
        ("admin", "Nurses", "/nurses"),
        ("admin", "Employees", "/hr"),
        ("admin", "Leave requests", "/hr/leave"),
        ("admin", "Medications", "/medications"),
        ("admin", "Stock items", "/inventory/items"),
        ("admin", "Suppliers", "/supply-chain/suppliers"),
        ("admin", "Equipment", "/facilities/equipment"),
        ("admin", "Maintenance requests", "/facilities/maintenance"),
        ("admin", "Incidents", "/quality"),
        ("admin", "Patient feedback", "/quality/feedback"),
        ("admin", "Report: patients", "/reports/patients"),
        ("admin", "Report: beds", "/reports/occupancy"),
        ("admin", "Report: revenue", "/reports/revenue"),
        ("admin", "Report: stock", "/reports/inventory"),
        ("admin", "Patients", "/patients"),
        ("admin", "Patients, a page near the end", "/patients?page=700"),
        ("admin", "Appointments", "/appointments"),
        ("admin", "Encounters", "/encounters"),
        ("admin", "Encounters of one patient", $"/encounters?patientId={h.Regular.Id}"),
        ("admin", "Prescriptions", "/prescriptions"),
        ("admin", "Lab orders", "/lab/orders"),
        ("admin", "Invoices", "/billing/invoices"),
        ("admin", "Invoices, a search", "/billing/invoices?text=last07"),
        ("admin", "Charge items", "/billing/charge-items"),
        ("admin", "Tariffs", "/tariffs"),
        ("admin", "New purchase order", "/supply-chain/purchase-orders/create"),
        ("admin", "Predictions", "/predictive"),
        ("admin", "Attention", "/attention"),
        ("doctor", "Notifications", "/notifications"),
        ("admin", "Emails and texts", "/messages"),
        ("admin", "Emails and texts, a search", "/messages?text=last07"),
        ("doctor", "Doctor dashboard", "/dashboard"),
        ("accounts", "Accounts dashboard", "/dashboard"),
        ("accounts", "Balances report", "/finance/reports?name=balances"),
        ("accounts", "Revenue report", "/finance/reports?name=revenue"),
        ("pharmacist", "Pharmacist dashboard", "/dashboard")
    ];
}
