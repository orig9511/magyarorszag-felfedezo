# CHANGELOG — phase 00 stabilizáció

## 4. kör (2026-12-21)
- PR #19 merge commit (0826a76) a main-be. Minden korábbi ág beépülése igazolva. Teljes bundle készült és restore-tesztelt (csak helyi).
- PR #1–#18 lezárása és ágtörlés BLOKKOLT (nincs igazolt tartós mentés). Kód nem változott; legacy NestJS backend érintetlen.

## 3. kör (2026-12-21)
- Audit lezárva: CLOSED_WITH_ACCEPTED_LEGACY_LIMITATIONS; legacy működési státusz PARTIAL. BUG-008/009 LEGACY / SUPERSEDED_BY_REBUILD.
- Új: FRONTEND-INVENTORY.md (route/komponens/modell/API leltár, fixture böngészős smoke), BUG-012. Kód nem változott.
- PR #19 merge-re kész (merge commit stratégia), nem merge-elve.

## 2. kör (2026-12-21)
- phase/00-stabilization (baseline 4db3664): dev-doc átemelve, jelentések commitolva, `csv-parse ^7.0.3` deklarálva, lockfile szinkronizálva (f7c7d5b).
- Nem commitolt javaslatok: patches/migrations-002-003-fix.patch.
- Új hibák: BUG-008 (séma/entitás eltérés, P0), BUG-009, BUG-010, BUG-011.
- Regresszió: nincs. Rollback: PR lezárása / `phase/00-stabilization` ág eldobása; main érintetlen.

## 1. kör
Dátum: 2026-12-21 | Forrás: main f2f1c8f / jelölt 4db3664 | Cél: —

- Repó/alkalmazás kód: **nincs módosítás, nincs commit, nincs push.**
- Hozzáadva (csak lokális, nem commitolt): dev-doc/reports/* (jelentések), patches/lockfile-sync.patch (javaslat).
- Döntés: baseline jelölt = 4db3664 (indok: BASELINE-REPORT.md).
- Regresszió: nincs. Rollback: `rm -r dev-doc/reports`; `git worktree remove /tmp/stab-baseline`.
- Következő lépés: tulajdonosi felülvizsgálat.
