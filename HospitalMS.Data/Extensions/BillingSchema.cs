namespace HospitalMS.Data.Extensions;

/// <summary>The tables of automatic charges, shared by the schema script and the migrations. They only add; care given before is not charged.</summary>
internal static class BillingSchema
{
    public static readonly string[] VisitCharges =
    [
        """
        CREATE TABLE IF NOT EXISTS "AutomaticPrices" (
            "Id" uuid NOT NULL,
            "Source" character varying(20) NOT NULL,
            "SourceKey" character varying(50) NOT NULL,
            "ChargeItemId" uuid NOT NULL,
            "UpdatedAtUtc" timestamp with time zone NOT NULL,
            CONSTRAINT "PK_AutomaticPrices" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_AutomaticPrices_ChargeItem" FOREIGN KEY ("ChargeItemId") REFERENCES "ChargeItems" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_AutomaticPrices_Source_SourceKey" ON "AutomaticPrices" ("Source", "SourceKey")""",
        """
        CREATE TABLE IF NOT EXISTS "VisitCharges" (
            "Id" uuid NOT NULL,
            "Source" character varying(20) NOT NULL,
            "SourceId" uuid NOT NULL,
            "PriceKey" character varying(50) NOT NULL,
            "EncounterId" uuid NOT NULL,
            "PatientId" uuid NOT NULL,
            "Description" character varying(300) NOT NULL,
            "Quantity" integer NOT NULL,
            "Status" character varying(30) NOT NULL,
            "InvoiceId" uuid,
            "InvoiceLineItemId" uuid,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            "CreatedByUserId" uuid NOT NULL,
            CONSTRAINT "PK_VisitCharges" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_VisitCharges_Encounter" FOREIGN KEY ("EncounterId") REFERENCES "ClinicalEncounters" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_VisitCharges_Patient" FOREIGN KEY ("PatientId") REFERENCES "Patients" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_VisitCharges_Invoice" FOREIGN KEY ("InvoiceId") REFERENCES "Invoices" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_VisitCharges_LineItem" FOREIGN KEY ("InvoiceLineItemId") REFERENCES "InvoiceLineItems" ("Id") ON DELETE SET NULL,
            CONSTRAINT "FK_VisitCharges_CreatedBy" FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_VisitCharges_Source_SourceId" ON "VisitCharges" ("Source", "SourceId")""",
        """CREATE INDEX IF NOT EXISTS "IX_VisitCharges_InvoiceId" ON "VisitCharges" ("InvoiceId")""",
        """CREATE INDEX IF NOT EXISTS "IX_VisitCharges_InvoiceLineItemId" ON "VisitCharges" ("InvoiceLineItemId")""",
        """CREATE INDEX IF NOT EXISTS "IX_VisitCharges_ToDecide" ON "VisitCharges" ("CreatedAtUtc") WHERE "Status" IN ('Open', 'CancelledAfterIssue')"""
    ];
}
