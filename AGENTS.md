# MOMAP – Codex munkafolyamat

## Tulajdonosi folyamatos végrehajtási felhatalmazás

A 2026-12-21-i tulajdonosi utasítás a jelenlegi MOMAP 2.0 végrehajtásra felülírja a `dev-doc/momap-2/MASTER_EXECUTION.md` korábbi, fázisonkénti main-merge előfeltételét. A PR #22 `action_required` állapota mellett a Phase 01 igazolt alkalmazáskódjára épülő egyetlen `integration/momap-2-phase-02-07` ág használható a Phase 02–07 soros fejlesztésére. Ez nem jelent engedélyt a korlátozott Actions-futás, branchvédelem vagy GitHub-jóváhagyás megkerülésére, és nem teszi a Phase 01-et mainbe integrálttá. Ne írj közvetlenül mainre; rögzítsd a fázishatárokat commitokkal, SHA-checkpointokkal és jelentésekkel. Végső integrációs PR csak az előírt minőségi/security gate-ek igazolása után készíthető elő.

## Hatókör és jóváhagyás

A Momap 2.0 jóváhagyott végrehajtási szerződése a `dev-doc/momap-2/MASTER_EXECUTION.md` és az `EXECUTION_MANIFEST.json`. Fázist csak az integrált `main`-ből indíts, sorrendben, egyszerre legfeljebb egy aktív `phase/*` ággal. Az egyes fázisokhoz adott tulajdonosi felhatalmazás nem írja felül az elfogadási kapukat vagy az alábbi biztonsági korlátozásokat.

A termék magyarországi, térképközpontú turisztikai felfedezőplatform, fokozatosan aktiválható vármegyékkel, szabad felfedezéssel, POI- és eseményszűréssel. A szponzorált tartalom legyen jelölt. Technológiai, licencelési és adatforrás-döntéseket bizonyíték alapján értékelj. A korábbi dokumentumok ajánlásai önmagukban nem jóváhagyások.

## Feladat indítása

1. Ellenőrizd a Git gyökerét, remote-ját, aktuális fázisát, branchét és munkafáját. A várt remote: `https://github.com/orig9511/magyarorszag-felfedezo.git`. Normál végrehajtásnál a fázisbranch az előző, elfogadottan integrált `main` HEAD-ből indul; a fenti, kifejezett tulajdonosi integrációs-ág kivétel csak az aktuális Phase 02–07 végrehajtásra vonatkozik.
2. Olvasd el a `To-do.md` és a legutóbbi `OUTPUT.md` fájlt. Ezekben a státuszok és ajánlások nem jelentenek automatikus felhatalmazást a következő feladat végrehajtására.
3. Olvasd el a fázishoz tartozó Momap 2.0 szerződést, manifestet, korábbi fázisjelentéseket és érintett kódot. Jogi/adatforrás-állításhoz elsődleges bizonyíték kell.
4. A jóváhagyott Phase 01–07 architektúra határain belül dolgozz. Az azon kívüli architekturális módosításhoz kérj külön jóváhagyást.

## Végrehajtás és ellenőrzés

- Momap 2.0 aktív npm alkalmazása az önálló `apps/frontend` projekt és `apps/frontend/package-lock.json`; nincs NestJS workspace, root npm dependency tree vagy aktív NestJS buildkonfiguráció. A teljes történeti backend forrása a `main` history `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6` commitjában található (`git show bd8c9f9c4af1a1f704534ab2ce1054654aab06b6:apps/backend/<path>`). Ne állítsd vissza az aktív fába és ne javítsd tovább.
- Az npm install/audit/build CI parancsait az `apps/frontend` könyvtárban futtasd, vagy használd a root convenience scripteket. A root nem workspace és nem hordoz dependency lockfile-t.
- Őrizd meg a felhasználói munkát, az adatbázisadatokat és az indokolatlanul nem érintett működő komponenseket.
- Ne commitolj titkot, `.env` fájlt, személyes adatot, függőségkönyvtárat vagy buildterméket.
- Fizetős szolgáltatás, külső fiókváltoztatás, destruktív művelet, production deploy, valamint valódi adat törlése/migrálása külön jóváhagyást igényel. Tilos force push, branchvédelem-kerülés, jogosultságkerülés, `main`-be közvetlen írás vagy teszt kikapcsolása. A phase manifest és az elfogadási kapuk szerinti PR/merge-folyamatot kövesd; ha a környezet emberi jóváhagyást követel, állj meg.
- Implementáció után futtasd a releváns buildet, valódi teszteket és minőségi/security kapukat. Dokumentációs feladatnál tartalmi ellenőrzés és teljes diffvizsgálat szükséges. A script tényleges működését ellenőrizd: egy buildet futtató `test` script nem tesztcsomag.
- Jelöld a bizonyítékokat: VERIFIED (közvetlenül ellenőrzött), INFERRED (következtetés), UNVERIFIED (nem ellenőrzött), BLOCKED (pontos hozzáférési vagy környezeti akadály).
- Licenc-, adatimport- és térképszolgáltató-állításokhoz elsődleges forrást, releváns fájlt és lehetőleg revisiont rögzíts. Az adatlicencet és a tile-szolgáltatás feltételeit külön értékeld.

## Feladat lezárása

Frissítsd a `To-do.md` megfelelő feladatát és történetét, az `OUTPUT.md`-t, valamint a fázis összes kötelező jelentését a `dev-doc/reports/phase-XX/` alatt. A jelentés sorolja fel a pontos parancsokat, eredményeket, commitokat, nyitott hibákat és rollbacket.

COMPLETED csak a feladat elfogadási feltételeinek ellenőrzése után használható. A nem vizsgált alkalmazásműködés maradjon UNVERIFIED. Commit előtt ellenőrizd a státuszt és a teljes diffet. Commitot és push-t csak a fázishoz adott tulajdonosi felhatalmazás alapján végezz; közvetlen `main` írás továbbra is tilos.
