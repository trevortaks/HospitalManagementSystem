# Hospital Management System: test plan and test cases

530 test cases for the ten roles, 27 functional areas and 15 end-to-end workflows of the system. Start with [section 1](01-scope-modules-roles.md).

| Section | Cases |
| --- | --- |
| [1 Executive summary](01-scope-modules-roles.md) |  |
| [2 System scope and assumptions](01-scope-modules-roles.md) |  |
| [3 System modules and functional areas](01-scope-modules-roles.md) |  |
| [4 User roles and responsibilities](01-scope-modules-roles.md) |  |
| [5 Role-based test case catalogue](02-role-cases.md) | 225 |
| [6 Module-based functional test cases](03a-module-cases-clinical.md) · [part 2](03b-module-cases-pharmacy-finance-wards.md) · [part 3](03c-module-cases-operations.md) | 189 |
| [7 End-to-end workflow test cases](04-end-to-end-cases.md) | 15 |
| [8 Negative and boundary test cases](05-negative-integration-data-cases.md) | 25 |
| [9 Integration test cases](05-negative-integration-data-cases.md) | 16 |
| [10 Data integrity test cases](05-negative-integration-data-cases.md) | 16 |
| [11 Security and access control test cases](06-security-nonfunctional-cases.md) | 23 |
| [12 Non-functional test plan](06-security-nonfunctional-cases.md) | 21 |
| [13 Test data requirements](07-data-traceability.md) |  |
| [14 Requirements traceability matrix](07-data-traceability.md) |  |
| [15 Test execution strategy](08-execution-defects-completion-risks.md) |  |
| [16 Defect management process](08-execution-defects-completion-risks.md) |  |
| [17 Test coverage and completion criteria](08-execution-defects-completion-risks.md) |  |
| [18 Risks, dependencies and outstanding questions](08-execution-defects-completion-risks.md) |  |

| File | Use |
| --- | --- |
| [test-cases.xlsx](test-cases.xlsx) | The same cases to run and record, with live progress, single steps, the full access matrix and traceability |
| [test-cases.csv](test-cases.csv) | One row for each step, for import into a test tool |
| [queries.sql](queries.sql) | Read-only checks DB-01 to DB-10 |

**Case IDs.** ROL, ACC: Role scenarios; access of a role to a module; PAT … AUD: Module cases, prefix as in section 3; E2E: End-to-end workflows; NEG, INT, DAT: Negative, integration, data integrity; SEC, NFR: Security, non-functional. IDs stay the same for good; new cases get the next free number.

**Use invented data and a separate test system only.** Never run these cases on the live system.
