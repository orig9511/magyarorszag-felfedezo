# MOMAP 2.0 — Indítóoldal (2026-12-21)
Ez a Phase 01–07 **kötelező** fejlesztési szerződése. Az előző `dev-doc/00_EXECUTION.md` kizárólag Phase 00-ra vonatkozott és **nem** tiltja az itt kifejezetten jóváhagyott új backend létrehozását. A repo korábbi `AGENTS.md` még auditkori fázisra és régi kiinduló branchre utal: az ütközést `DECISIONS.md` dokumentálja; implementáció előtt az agent aktualizálja az AGENTS.md aktuális hatókörét ellenőrzött PR-rel, megőrizve a biztonsági tiltásokat.
## Kötelező olvasási sorrend
1. `MASTER_EXECUTION.md` (hatókör, automatizmus, gate-ek)
2. `ARCHITECTURE.md`, `REPOSITORY_CONTRACT.md`, `DATABASE_SCHEMA.md`, `API_CONTRACTS.md`
3. `DATA_ENGINE_SPEC.md`, `SECURITY_OPERATIONS.md`, `MARKET_INTELLIGENCE.md`
4. `phases/01.md` ... `phases/07.md` csak a megfelelő sorrendben
5. `EXECUTION_MANIFEST.json`, `DECISIONS.md`, `CLOUD_SETUP.md`
6. A Phase 00 audit: `dev-doc/reports/`, különösen `FRONTEND-INVENTORY.md` és `KNOWN-BUGS.md`.
## Indítás előfeltétele
- A dokumentációs PR bekerült a main ágba; **phase/01-backend-foundation csak az integrált main-ből** indulhat.
- A PR #20 zárójelentését meg kell vizsgálni: ha még nyitott, audit metadata konfliktusmentesen integrálandó, de ez nem ok a legacy backend foltozására.
- Supabase hozzáférés NEM feltétel az első fázishoz. Titkokat ne kérj chatben, ne másolj GitHubra; izolált Docker PostGIS fallback.
- `STOP` a Phase 07 végén teljes tulajdonosi review-ra. Phase 08/09, éles deploy, fizetés, domainvétel nincs engedélyezve.
## Hivatalos Copilot/Codex prompt
A beszélgetésben adott indítóprompt használható; gépi állapotvezérlés: `EXECUTION_MANIFEST.json`.
