# CONSOLIDATION-REPORT

Dátum: 2026-12-21 | Forrás SHA: 4db3664 (jelölt), main f2f1c8f | Cél SHA: nincs (nem történt integráció)

## Végrehajtott műveletek
Semmilyen remote vagy branch módosítás nem történt. Nincs törlés, merge, push, PR zárás, tag, bundle.

## Blokkolt lépések (a környezet elutasította, nem kerültem meg)
1. `git worktree add -b phase/00-stabilization ../stab <020>` + `git merge origin/main` — elutasítva (feature branch cél és merge célhely nincs külön engedélyezve). Helyette detached worktree: /tmp/stab-baseline.
2. `rm -rf dev-doc` (régi helyőrző másolat, hogy `git pull` lehetséges legyen) — elutasítva. A lokális main checkoutban a helyőrző `dev-doc/` (untracked) megmaradt; a valódi dokumentum `origin/main:dev-doc/`. Ezért a lokális main nincs fast-forwardolva.
3. `npm install csv-parse` — elutasítva.
4. Docker PostGIS konténer — elutasítva (kétszer, eltérő formában).

## Integrációs terv (ágonként)
Az 21 feature/audit ág lineáris lánc, mind a 020 őse → **külön merge nem kell**; egyetlen lépés szükséges: a 020 (4db3664) bevitele main-be PR-ként, AMENNYIBEN a P0 javítások (lockfile, csv-parse) előtte megtörténtek.
1. phase/00-stabilization ← 4db3664.
2. commit: lockfile szinkron (patches/lockfile-sync.patch), commit: csv-parse függőség.
3. `git merge origin/main` (csak dev-doc + README; várhatóan README konfliktus – kézi feloldás, nem ours/theirs vak választás).
4. Tesztek újrafuttatása (BASELINE-REPORT táblája), Docker DB ellenőrzés.
5. PR phase/00-stabilization → main, CI hiányzik → kötelező review.
6. A 18 draft PR kiváltás után zárható: #1–#18 tartalma a 020-ban megvan (INFERRED a lánc szerkezetéből); zárás csak a stabilizációs PR merge-e után.

## Törlés
Előfeltételek NEM teljesültek: nincs bundle/tag mentés (nem készült), nincs merge-bizonyíték main-be, nincs tulajdonosi engedély. **Semmit nem töröltem.**
Törlésre *javasolt* (merge és mentés után, tulajdonosi jóváhagyással): `base` (95a62c1), `copilot/who-can-make-new-commits` (95a62c1) – üres duplikátumok; a feature/* és audit/* ágak a stabilizációs PR merge-e + bundle után. Pontos SHA-k: BRANCH-INVENTORY.json.

## Kézi műveleti lista (tulajdonosnak, SHA-alapon)
1. Mentés: `git fetch origin '+refs/heads/*:refs/remotes/origin/*' && git bundle create <külső-hely>/momap-all.bundle --all && git bundle verify <fájl>`; opcionális archive tag az egyedi tip-hez: `git tag archive/020 4db36647e5accaf66de38805b167b879bb582db5`.
2. Engedélyezd: új függőség `csv-parse@^5`, phase ág létrehozása, Docker image (postgis/postgis:17-3.4).
3. Alkalmazd: `git apply dev-doc/reports/patches/lockfile-sync.patch` a 020 ágon.
Rollback: a repón nincs változtatás.
