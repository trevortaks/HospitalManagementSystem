# Single tenant

HospitalMS serves **one hospital per installation**. There is no tenant identifier in URLs, tokens or tables.

An earlier version was multi-tenant. That code was removed (`20260607000000_RemoveMultiTenancy` in the
migration history), and the earlier instructions in this file no longer apply. The first EF migrations and
their model snapshot still mention a `Tenant` table; they are not run, and Phase 8 of
[DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) replaces them.

To serve another hospital, run another installation with its own database, secrets and address.
