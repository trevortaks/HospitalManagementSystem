namespace HospitalMS.Data.Extensions;

/// <summary>The tables of pharmacy stock, shared by the schema script and the migrations. They only add; existing rows stay as they are.</summary>
internal static class PharmacySchema
{
    public static readonly string[] MedicationStock =
    [
        """ALTER TABLE "Medications" ADD COLUMN IF NOT EXISTS "InventoryItemId" uuid REFERENCES "InventoryItems" ("Id") ON DELETE RESTRICT""",
        """CREATE INDEX IF NOT EXISTS "IX_Medications_InventoryItemId" ON "Medications" ("InventoryItemId")""",
        """
        CREATE TABLE IF NOT EXISTS "StockBatches" (
            "Id" uuid NOT NULL,
            "ItemId" uuid NOT NULL,
            "BatchNumber" character varying(64) NOT NULL,
            "ExpiryDate" date,
            "Quantity" integer NOT NULL,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            CONSTRAINT "PK_StockBatches" PRIMARY KEY ("Id"),
            CONSTRAINT "CK_StockBatches_Quantity" CHECK ("Quantity" >= 0),
            CONSTRAINT "FK_StockBatches_Item" FOREIGN KEY ("ItemId") REFERENCES "InventoryItems" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_StockBatches_ItemId_BatchNumber" ON "StockBatches" ("ItemId", "BatchNumber")""",
        """CREATE INDEX IF NOT EXISTS "IX_StockBatches_ExpiryDate" ON "StockBatches" ("ExpiryDate") WHERE "Quantity" > 0""",
        """ALTER TABLE "StockTransactions" ADD COLUMN IF NOT EXISTS "BatchId" uuid REFERENCES "StockBatches" ("Id") ON DELETE RESTRICT""",
        """CREATE INDEX IF NOT EXISTS "IX_StockTransactions_BatchId" ON "StockTransactions" ("BatchId")""",
        """
        CREATE TABLE IF NOT EXISTS "StockShortages" (
            "Id" uuid NOT NULL,
            "ItemId" uuid NOT NULL,
            "PrescriptionId" uuid NOT NULL,
            "Quantity" integer NOT NULL,
            "Reason" character varying(500) NOT NULL,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            "CreatedByUserId" uuid NOT NULL,
            "ResolvedAtUtc" timestamp with time zone,
            "ResolvedByUserId" uuid,
            "Resolution" character varying(500),
            CONSTRAINT "PK_StockShortages" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_StockShortages_Item" FOREIGN KEY ("ItemId") REFERENCES "InventoryItems" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_StockShortages_Prescription" FOREIGN KEY ("PrescriptionId") REFERENCES "Prescriptions" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_StockShortages_CreatedBy" FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_StockShortages_ResolvedBy" FOREIGN KEY ("ResolvedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_StockShortages_PrescriptionId" ON "StockShortages" ("PrescriptionId")""",
        """CREATE INDEX IF NOT EXISTS "IX_StockShortages_Open" ON "StockShortages" ("ItemId") WHERE "ResolvedAtUtc" IS NULL"""
    ];
}
