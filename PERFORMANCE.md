# Performance

What pages cost in a large hospital, measured before and after Phase 14, and how to measure again.

## What was measured

`PageMeasurements` starts the real web app and API with PostgreSQL, fills the database with an invented hospital
(`SyntheticHospital`: 20,000 patients, 400 staff, 60,300 visits, one patient with 300 of them, 2,000 medications, stock
items, suppliers and so on) and opens each page as a signed-in user. The same size always gives the same records. Nothing in
it comes from real people.

- **ms** is the median of 11 openings from the browser's request to the whole page, after a warm-up. Web app, API and database
  run on one machine without a network between them, one page at a time.
- **Queries** and **rows** are what the API asked of the database and read from it. They do not depend on the machine.
- **KB** is the page itself, before compression.

Both versions were measured with the same tool on the same machine, one after the other, on 28 December 2026 (PostgreSQL 16.16,
.NET 10, a shared cloud machine). A second run of the new version gave the same picture; differences of a few milliseconds
mean nothing.

| Page | ms before | after | Queries before | after | Rows before | after | KB before | after |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Admin dashboard | 56 | 45 | 21 | 22 | 25,363 | 71 | 41 | 41 |
| Patient with a long history | 98 | 10 | 14 | 7 | 3,284 | 23 | 933 | 38 |
| Doctors | 21 | 11 | 2 | 5 | 403 | 38 | 305 | 82 |
| A busy doctor | 559 | 25 | 10 | 13 | 32,266 | 77 | 11,829 | 57 |
| Nurses | 12 | 12 | 2 | 5 | 403 | 38 | 575 | 82 |
| Employees | 22 | 10 | 6 | 7 | 1,209 | 48 | 683 | 74 |
| Leave requests | 33 | 9 | 4 | 3 | 2,006 | 30 | 1,099 | 47 |
| Medications | 90 | 13 | 2 | 3 | 2,003 | 30 | 7,903 | 122 |
| Stock items | 44 | 12 | 4 | 5 | 4,006 | 34 | 1,744 | 50 |
| Suppliers | 27 | 8 | 2 | 3 | 2,003 | 30 | 2,100 | 53 |
| Equipment | 57 | 12 | 4 | 5 | 2,006 | 33 | 3,746 | 77 |
| Maintenance requests | 58 | 20 | 8 | 7 | 4,412 | 436 | 1,867 | 96 |
| Incidents | 30 | 9 | 2 | 3 | 2,003 | 30 | 1,769 | 54 |
| Patient feedback | 31 | 13 | 5 | 6 | 6,007 | 41 | 1,606 | 52 |
| Report: patients | 15 | 17 | 2 | 5 | 20,003 | 26 | 35 | 35 |
| Report: beds | 3 | 4 | 2 | 2 | 3 | 3 | 27 | 27 |
| Report: revenue | 48 | 39 | 4 | 5 | 72,365 | 22 | 33 | 33 |
| Report: stock | 5 | 5 | 2 | 3 | 2,003 | 50 | 60 | 60 |
| Patients | 18 | 19 | 3 | 3 | 30 | 30 | 155 | 155 |
| Patients, a page near the end | 35 | 35 | 3 | 3 | 30 | 30 | 155 | 155 |
| Appointments | 10 | 9 | 5 | 5 | 433 | 166 | 100 | 100 |
| Encounters | 35 | 12 | 3 | 3 | 105 | 105 | 66 | 66 |
| Encounters of one patient | 10 | 11 | 5 | 5 | 109 | 109 | 67 | 67 |
| Prescriptions | 26 | 10 | 3 | 3 | 30 | 30 | 78 | 78 |
| Lab orders | 17 | 11 | 3 | 3 | 80 | 80 | 75 | 75 |
| Invoices | 38 | 13 | 3 | 3 | 80 | 80 | 54 | 54 |
| Invoices, a search | 164 | 82 | 3 | 3 | 80 | 80 | 55 | 55 |
| Charge items | 4 | 4 | 2 | 3 | 43 | 30 | 73 | 57 |
| New purchase order | 30 | 1 | 4 | 0 | 4,006 | 0 | 521 | 30 |
| Predictions | over 3 minutes ¹ | 76 | | 5 | | 16 | | 34 |
| Attention | 6 | 6 | 9 | 9 | 14 | 14 | 0 | 0 |
| Doctor dashboard | 400 | 15 | 11 | 12 | 27,423 | 47 | 33 | 33 |
| Accounts dashboard | 25 | 29 | 15 | 14 | 24,548 | 28 | 15 | 15 |
| Balances report | 476 | 487 | 7 | 7 | 24,130 | 24,130 | 5,296 | 52 |
| Revenue report | 383 | 359 | 7 | 7 | 8,574 | 8,574 | 19 | 19 |
| Pharmacist dashboard | 4 | 3 | 6 | 5 | 411 | 10 | 11 | 11 |

¹ The old page was still working on its first view after more than three minutes, when it was stopped. It compared every patient
with every recent encounter in memory.

What the numbers say:

- Pages that showed whole tables now read one page of them. The biggest gains are a busy doctor's page, the doctor dashboard,
  the patient page and Predictions.
- Two reports count in the database instead of loading every patient or payment. That saves the rows, but hardly any time: the
  patients report takes as long as before. With many people at once, the API holds much less in memory; that was not measured.
- Balances and the finance revenue report still go through every open invoice, or every invoice of the period: their
  allocation rules are applied in one place in C#. Balances shows the 100 who owe the most, with everyone one click away, so the
  page is small while its time is the same.
- A search with text reads the whole list in the database (`LIKE '%word%'`). Trigram indexes (`pg_trgm`) would help once
  lists are several times larger; that needs an extension on the server, so it is left for when it matters.
- Later pages cost more than the first because the database skips the rows before them: page 700 of the patients takes about twice
  as long as page 1. Search and sorting are the way to old records.

## Query plans

The five lists that open with the newest first read and sorted their whole table for 25 rows. For encounters:

```
Limit (actual rows=25)                                            Limit (actual rows=25)
  -> Sort (top-N heapsort)                                          -> Incremental Sort
       -> Seq Scan on "ClinicalEncounters" (actual rows=60300)           -> Index Scan Backward using "IX_ClinicalEncounters_StartedAtUtc" (actual rows=26)
Execution Time: 12.0 ms                                           Execution Time: 0.2 ms
```

The migration `NewestFirstIndexes` adds an index on the date of encounters, invoices, prescriptions, laboratory orders and imaging
requests. An index on doctor and date was tried as well: PostgreSQL did not use it, so it was not added.

## Keeping it so

`PageCostTests` runs with the other PostgreSQL tests, also in CI. It opens the same pages in a small hospital and in one with four times
the records, and fails when a page needs more queries, or clearly more rows, in the larger one. Times are not tested: they
differ from machine to machine. On the code before Phase 14 it fails for 17 pages. When you add a page with a list, add it to
`MeasuredPages`.

`PostgresSummaryTests` compares what PostgreSQL adds up with the same records added up in memory.

## Measuring again

See [TESTING.md](TESTING.md#performance) for the command. It takes about a minute and a half, writes the table and the most expensive
queries of each page to a file, and needs a test server: it creates a database of its own and drops it afterwards.
