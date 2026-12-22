# Agent handoff

The proposed next common baseline is the verified head of draft `integration/momap-2-reconciled` after owner review and applicable CI. Until then, keep agent PR #23 and #24 and their branch heads intact.

| DI stage | Reconciled status |
| --- | --- |
| DI-00 | Prior work and recovery inputs inventoried. Shared contract submitted for owner review. |
| DI-01 | Engine acquisition and bounded municipal processing implemented and tested. Operational Identity activation remains gated. |
| DI-02 | Passive discovery, rights and scheduling rules verified in fixtures. Durable registry and authorized live source controls pending. |
| DI-03 | SubscriptionBatch tested in offline mode. Durable job and budget services pending. Paid provider disabled. |
| DI-04 | Quality, duplicate review, lifecycle and snapshot services integrated. Privileged moderation endpoints remain gated. |
| Gate 1 | BLOCKED on live authorized admin flows, MFA, revocation, protected writes and applicable CI. |
| DI-05–07 | NOT_RUN as Data Intelligence stages. Reconciliation extends CI and rehearses the recovered migration while national job execution and operational release gates remain pending. |
| DI-08 | NOT_RUN for Budapest/Debrecen acquisition. Geographic import was a disposable database validation. |

## Agent A

1. Confirm the approved rights/job contract and build the durable source policy, with migration draft owned by the integration lead.
2. Carry source provenance through durable candidates and run reservation. Cover incomplete rights, retries, cancellation and cross-worker idempotency under synthetic fixtures.
3. Add durable subscription job metadata and replay-safe linkage to moderation. Keep API providers disabled. Verify that live probes require an explicit approved source.

## Agent B

1. Reconcile the original [recovered Identity sources](recovered-identity/) into framework-backed stores using the owner-approved 10.0.16 review. Request the reviewed additive identity migration.
2. Restore the original authentication tests to the active test project when their prerequisites exist. Cover anonymous and cross-org denial, MFA assurance per session, revocation, CSRF, throttling, key persistence and one-time provisioning under contention.
3. Connect the standalone admin to approved scoped DTOs. Keep the fixture route independent of all privileged operations. Retest both public and admin builds and verify workflow behavior on the integration-target draft.

## Branch synchronization

Fetch the agreed exact candidate SHA after owner approval. Preserve both old agent refs. Start each next-task checkout from the approved SHA, then use `git range-diff` and ancestry checks against the old PR to identify work already integrated. Cherry-pick only agent commits absent from the candidate and needed for the next task. Avoid rebasing or force-updating either published agent branch. Reconcile shared migrations through the integration lead.
