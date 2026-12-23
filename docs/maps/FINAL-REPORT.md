# MOMAP basemap handoff

## Vezetői összefoglaló

A MOMAP térképe saját, verziózott PMTiles archívumot tud betölteni. A térképen a vármegyehatárok, a helyek és az események továbbra is az alkalmazás meglévő API-jából származnak. A világos és sötét megjelenés váltása megőrzi a nézetet és a kijelölést. Alaptérképhiba esetén a vármegyehatárok és a találatok elérhetők maradnak.

A magyarországi archívum a környező területekkel együtt elkészült és ellenőrzött. Az R2 és a tényleges CDN-forgalom tulajdonosi ellenőrzése még hátravan. **Feltételes GO stagingre**, az alábbi ellenőrzések után. A z12 országos változat a kisebb méretet részesíti előnyben. Egyes utcák, épületek és közlekedési részletek sűrűbb, külön jóváhagyandó archívumban érhetők el.

## Tulajdonosi teendők

- [ ] Ellenőrizd a draft PR pontos commitját, a CI-t és a térképképeket. A telepítés csak jóváhagyás után történjen.
- [ ] Ellenőrizd az ODbL közzétételt, az adatok forrásmegjelölését és az adminisztratív határok meglévő licencigazolását.
- [ ] Készítsd el vagy ellenőrizd a nemzeti archívumot. Állítsd be kizárólag a staging R2 bucketet, a CORS-t és a tiles.momap.online címet.
- [ ] Ellenőrizd a tartománykérések HTTP 206 válaszait, az ETag egyezését és a teljes ellenőrzőösszeget. Mérd a CDN-találatokat és az R2 olvasásokat külön.
- [ ] Kapcsold be a staging runtime konfigurációban az ellenőrzött URL-t. Teszteld Budapestet, Debrecent, a telefonos használatot, a szűrőket és a hibából visszaállást. Őrizd meg az előző URL-t.
- [ ] A momap.hu éles környezet csak külön jóváhagyás és ismételt ellenőrzés után változhat.

## Engineering handoff

Baseline **8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e**. Branch **feature/momap-pmtiles-r2**. The draft PR records the final SHA and hosted checks. No change was required to the staging deployment branch or database contracts.

| Area | Evidence and integration order |
| --- | --- |
| Design, licensing and boundaries | Read [Architecture and ADR](ARCHITECTURE.md) and [geographic sources and licensing](DATA-SOURCES.md). Protomaps v4.15.2, OSM and Natural Earth, PMTiles v3, local Noto glyphs. |
| Size and coverage | National z0–12, 331,865,426 bytes, bbox 15.3,44.9,24,49.5. Budapest–Debrecen pilot z0–12, 7,019,153 bytes. CI uses a smaller z0–6 fixture. |
| Test and screenshots | [Measured performance and commands](TEST-REPORT.md). Browser and transport controls execute independently of R2. The GitHub Actions artifact contains Light, Dark and mobile screenshots. |
| Cost | [Six-volume monthly forecast](COST-MODEL.md). Shared CDN hit rates are estimates. Direct R2 was selected over an additional Worker. |
| Deployment | Follow [the owner commands](DEPLOYMENT.md), preserve existing staging activation, approve object publication, verify it, then change runtime config. |
| Residual risks | Managed DNS/R2/CDN and real mobile GPU behavior still require owner verification. Large archives above plan cache limits can amplify R2 reads. Treat z13+ as a separately measured detail tier. Validate rights on independently imported administrative data. |
| Roll back | Restore the last reviewed runtime archive URL or the geometry-only profile. Archive data is immutable and owner deletion is separate. |
