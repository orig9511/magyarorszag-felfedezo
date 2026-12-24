# Editorial event intake: Budapest + Debrecen

## Status

30 candidate facts (15/15) are retained in [the candidate manifest](event-pilot-2026-12-24.json). They are **not licensed/approved records, not sponsored listings, and not published events**. Event-specific pages, schedule changes, full resolution venue coordinates, permission scope and attribution still need reviewer verification. Some links are calendar or venue pages, not permanent event-detail links. Do not copy descriptive prose, media or ticketing database content. Keep partner accommodation and restaurant inventory out of organic POIs and events.

## Source-rights review (2026-12-24)

These are research evidence, not legal clearance. The review must identify the exact data fields, the source/organizer's authority, commercial reuse terms, attribution, permitted retention and update/cancellation handling. A public URL, robots allowance, ticket link or no paywall is not approval.

| Publisher / domain in the candidate batch | Evidence / action | Status |
| --- | --- | --- |
| Müpa (mupa.hu) | [Official site](https://mupa.hu/). Request the organizer's permission or an explicitly reusable feed; replace generic calendar links with individual program references. | Not approved |
| Dürer Kert (www.durerkert.com) | [Official calendar](https://www.durerkert.com/events). Verify the individual record and year; the downloads page does not establish commercial calendar reuse. | Not approved |
| Hungarian State Opera (www.opera.hu, www.digitar.opera.hu) | [Official website policy](https://www.opera.hu/hu/hirek/adatkezelesi-tajekoztato/). Website content protections are not a grant to republish a calendar. Check actual event and archive/production distinction. | Not approved |
| A38 (www.a38.hu) | [Official site](https://www.a38.hu/). Confirm organizer-provided facts and commercial reuse basis. | Not approved |
| Jegy.hu (www.jegy.hu) | [Official site](https://www.jegy.hu/). Verify ticketing terms and prefer direct organizer permission/feed; do not assume ticket-link reuse equals licensed aggregation. | Not approved |
| Kodály Filharmónia (www.kodalyfilharmonia.hu) | [Official site](https://www.kodalyfilharmonia.hu/). Confirm current dates, venue coordinates and permission. | Not approved |
| Csokonai Színház (csokonaiszinhaz.hu) | [Impresszum](https://csokonaiszinhaz.hu/impresszum/). Website materials require attention to the stated permission requirements. Confirm exact theater entrance for approximate points. | Not approved |

Ask organizers for permission to republish factual title, date/time, venue, coordinates, organizer URL, source attribution and cancellation updates on a commercial discovery service, with a direct link back to the official listing. A partnership advertisement is a separate agreement. No permission request was sent.

## Safe owner workflow

This new command accepts an immutable local candidate file and reviewed source/decision files. It does not fetch any websites, start the worker, call an AI provider, modify the schema, or insert canonical events, POIs or public snapshots. Use the existing release backup/restore gates, a reviewed build, restricted staging writer identity and private operator directory. **Do not run on production**.

```bash
candidate="$(realpath docs/presentation/event-pilot-2026-12-24.json)"
candidate_sha=$(sha256sum "$candidate" | cut -d ' ' -f1)
dotnet run --project services/Momap.DataEngine -- event-batch validate "$candidate" "$candidate_sha"
```

This validation is offline, without a connection string. It checks declared city counts, duplicate identities/fingerprints, explicitly offset Budapest-local timestamps, field limits, candidate-only flags, public HTTPS links and broad city bounds. A valid file is not proof of venue accuracy or data rights.

For each **actually approved** publisher and exact origin hostname, the owner prepares a source JSON outside Git. The required fields are `id` (new GUID), `name`, `originUrl`, `legalBasis`, `licenseUrl` (actual policy or license HTTPS URL), `attribution`, `owner`, `rightsEvidence` (sanitized evidence reference), and `robotsPolicy` ("allowed" only when verified under the existing moderation policy). Maintain the original approval evidence privately. Never use an example license as actual proof. The command refuses existing IDs instead of overwriting policies. Registration is offline, disabled, zero request budget and zero cost cap. The engine's automatic source policy cannot schedule this adapter.

For approved rows only, create a private review JSON containing `candidateSha256` and an `approvals` array. Every item requires `externalId`, `sourceId`, `licenseUrl` matching the registered source, `rightsEvidence`, `recheckedAt` (ISO timestamp within 48 hours), `venueConfirmed` and `eventConfirmed` (true only after actual checks). No default approvals are supplied, and expired events cannot be staged. For any coordinate or event correction, edit the candidate, review its new hash, and select the corrected record before first stage.

Use the reviewed worker build and the private env/storage mounts as in [DEPLOYMENT.md](DEPLOYMENT.md). In addition, mount a durable restricted raw directory and configure `Momap__DataEngine__RawPayloadDirectory` to it. Keep `Momap__DataEngine__Enabled=false` and `Momap__DataEngine__NetworkFetchEnabled=false`. Example command arguments (not a live execution):

```bash
source_file="$(realpath "$source_file")"
review_file="$(realpath "$review_file")"
source_sha=$(sha256sum "$source_file" | cut -d ' ' -f1)
review_sha=$(sha256sum "$review_file" | cut -d ' ' -f1)
# Only after owner reviews and separately approves these exact files and staging write window:
dotnet run --project services/Momap.DataEngine -- event-batch register "$source_file" "$source_sha" "--approve=$source_sha"
dotnet run --project services/Momap.DataEngine -- event-batch stage "$candidate" "$candidate_sha" "$review_file" "$review_sha" "--approve=$review_sha"
```

Use the same exact files for an idempotency retry. A change to a previously staged identity, a matching fingerprint, an unapproved source or an unknown county refuses the transaction; no implicit corrections or merges. Raw payload files are content-addressed and can remain as unreferenced private artifacts on a failed DB transaction. Review source data and staging IDs via controlled operator access.

**Publication is deliberately separate.** The current staging ingress denies admin writes, and the recovered admin API does not expose event moderation endpoints. Before activating that surface, implement/test an owner-operated or MFA-protected path to the existing EventQualityService.QueuePendingAsync / DecideAsync and SnapshotPublisher.PublishAsync, with a baseline published snapshot and review of duplicate candidates, source identity and expiry. Do not treat pending intake as visible public entries. Keep restricted ingress unchanged. The public snapshot switch must be tested with before/after API viewport and mobile search checks. Never write directly to canonical tables to work around the gate.

For POIs, the prior OSM research import and ODbL redistribution approval remain separate. Use the #34-filtered candidate extraction (organic attractions/nature/other only) and the existing poi-batch staged/snapshot process. No change to momap.hu.
