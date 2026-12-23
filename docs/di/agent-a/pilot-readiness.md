# Budapest and Debrecen pilot readiness

The pilot is **fixture-only** on this candidate. No city site was fetched or approved during this mission. Prior research lists the following candidate leads. Its robots observations and website checks are historical. Re-review current terms and acquire evidence before approving access, extraction, storage or republication.

| City | Candidate | Qualification needed |
| --- | --- | --- |
| Budapest | budapestinfo.hu | Confirm operator, content-reuse terms and a permitted feed or bounded HTML scope. Prior review was unable to assess the rendered terms. |
| Budapest | budapest.hu | Confirm a specific municipality-owned calendar endpoint, data license, and all four rights decisions. |
| Debrecen | visitdebrecen.com | Ask for a licensed feed or written permission for a defined path and fields. Prior review identified no reuse terms. |
| Debrecen | debreceniprogramok.com | Resolve ownership and obtain permission. Prior research reported all rights reserved. |
| Debrecen | debrecen.hu | Require written storage and processing consent before activation. Prior research explicitly identified that restriction. |

Historical evidence: [Event and POI data ingestion research](../../research/05-event-and-poi-ingestion.md).

## Restricted worker configuration

Use one mapping per approved source in a dedicated pilot worker. The template below intentionally has an empty allowlist and network access disabled.

```json
{
  "Momap": {
    "DataEngine": {
      "Enabled": false,
      "NetworkFetchEnabled": false,
      "PilotOnly": true,
      "PilotSources": {},
      "AllowedHosts": [],
      "MunicipalSources": {}
    }
  }
}
```

Add each **existing approved registry source ID** as a canonical GUID key in `PilotSources` with value `Budapest` or `Debrecen`. Use the separate reusable municipal CSS profile under `MunicipalSources:<source-guid>` for each licensed page collection. Scope path, request count, delay, pagination and sitemap to the operator's approval. Verify each proposed profile against a reviewed example for its city with `selector-review`. Include only approved hosts in `AllowedHosts`. Start an authorized live pilot only after reviewing all four rights and agreeing limits. An empty pilot allowlist schedules no sources.

The candidate inbox collects pending observations. It never approves the corresponding registry row. `source-health` reports recent success and failure for an approved source identifier without fetching. The pilot has five historical leads, zero newly qualified sources, zero live fetches, zero live events and EUR 0 provider spend. Consequently accuracy, freshness, duplication, failure rate and moderation time for live content are unmeasured.

## Shared handoff

The Identity migration is first. Agent A's subsequent shared change needs a reviewed registry and acquisition contract before adding persistent rights decisions, partitioned job rows, expiring leases with fencing, retries, dead-letter, cancellation or checkpoints. Candidate evidence files remain intake artifacts and are not the future shared schema. Review AI job state and atomic budget reservation after registry and acquisition persistence. Agent B retains ownership of the privileged approval, moderation and pilot UI surfaces. [Migration plan](../reconciliation/MIGRATION-PLAN.md).
