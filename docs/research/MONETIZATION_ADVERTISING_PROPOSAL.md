# MOMAP monetization and non-intrusive advertising proposal

**Status:** Research and design only — no code, migrations, live advertising, accounts, or infrastructure changed.
**Research date:** 2026-12-23.
**Repository baseline:** PR #29 head `8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e`; research branch is based on this exact commit.
**Scope:** Public Angular experience, publisher options, privacy and disclosure considerations, revenue sensitivity, and an optional future module. This is not legal advice, an approval to advertise, or an instruction to activate an ad provider.

## Executive recommendation

Start with **direct, fixed-fee local sponsorships** in the Budapest and Debrecen discovery lists, not a general programmatic-ad rollout. A small, clearly disclosed sponsored event/place card is a better early fit for Momap's local intent and currently visible partner proposition than a broad display network. Use affiliate links only when they are genuinely useful on an event/place detail and a suitable partner is approved. Treat display networks as a later experiment: at low traffic, Hungary-focused inventory and unknown fill/publisher RPM make their likely income small and unpredictable, while third-party scripts add consent, performance, policy, and operational work.

Keep all paid inventory **OFF by default**. Do not mix payment into editorial ranking, organic event/POI data, map geometry, or marker clustering. Never put ads over the map, use paid pins, pop-ups, autoplay video, forced interstitials, deceptive ads, or late-injected layout-shifting banners. Existing ad slots and `sponsored` card flags are UI hooks, not an activated monetization system or a compliance approval.

## 1. Product and frontend inspection

**VERIFIED at the PR #29 baseline:** public Angular is under `apps/frontend`; it has a landing page, a map-first `/explore` route, and a `/g/:slug` guest-guide route. The explorer uses a scrollable results pane beside the map on desktop and switches between map/list views on screens at or below 900px. POIs and events are requested by visible viewport; the list and map receive the same result set. It currently shows up to 20 results before “show more,” has category/date filters, a keyboard-operable result list, and a selected-result detail panel in the results pane. There is no separate public event/POI detail route in the inspected route table.

- `apps/frontend/src/app/features/landing/landing.component.html` presents the brand/navigation, county-map illustration, category cards, editorial inspiration cards, partner proposition and footer. Three `app-ad-slot` instances are already placed after categories, after inspiration, and before the footer.
- `apps/frontend/src/app/shared/ads/ad-slot.component.ts` is layout-only: it does not load a script, fetch ads, set cookies, or initialize AdSense. `apps/frontend/src/app/core/config/ads.config.ts` defaults `enabled` to `false` and has no publisher or slot IDs.
- `apps/frontend/src/app/features/explore/explore.component.html` marks `card.sponsored` as “Szponzorált” on result cards and selected details. `event-list.component.ts` has a separate English “Sponsored” badge, but route/component inspection did not establish it as the primary public explorer. An entity's `sponsored` boolean does not supply campaign administration, a sponsor identity, campaign dates, paid-ranking controls, or ad measurement.
- `apps/frontend/src/app/core/privacy/consent.service.ts` stores only local `analytics` and `marketing` booleans. It is not a certified CMP, does not describe vendors or purposes, and by itself is insufficient to support Google or other third-party advertising.
- `apps/frontend/src/app/features/landing/landing.component.scss` already has responsive card grids and reduced-motion handling. `explore.component.scss` has a narrow scrollable results pane, 900px mobile switch, visible focus styles and map-side controls; this makes map overlays and mobile banners particularly intrusive.
- The landing's three slots are broad full-width areas; the existing slot frame's 90px minimum height is not a complete fixed-size reservation for arbitrary creatives. Lazy/consent-gated insertion must not shift content.

**UNVERIFIED:** actual visitor counts, page views, geography mix, current revenue, sponsor demand, suitable event inventory, live ad acceptance, real mobile usability with ads, and the eligibility of this domain for any provider. No analytics evidence or live user measurements were inspected.

## 2. Market options and practical fit

Provider details below were checked against provider, regulator, or project sources available on 2026-12-23. Eligibility and program terms can change; confirm the live application and contract before applying. No public source supplies a guaranteed Momap CPM, fill rate, or net revenue.

| Model/provider | Eligibility, commercial terms and integration evidence | Momap assessment |
|---|---|---|
| **Direct-sold local sponsorship** | No network traffic threshold or standard rate. Momap would sell a defined, time-limited placement directly to a venue, event organizer, tourism business or accommodation partner. Requires advertiser checks, written scope, creative rights, invoice/tax handling, placement controls and a clear commercial disclosure. | **Best first channel.** Strong local fit and no required third-party ad tag. High manual sales/servicing effort; start with one city and one placement. |
| **Google AdSense** | Google publishes no minimum traffic threshold in its eligibility page; it does require publisher eligibility, original/high-quality content and policy compliance. Google's site-readiness advice warns against scraped/copyrighted content. Ad code and approval are required; Google controls serving and invalid-traffic enforcement. Google does not publish a Momap-specific or guaranteed publisher RPM. | Plausible later for the content-rich landing/editorial pages. Poor first fit for the map canvas and narrow result pane. Existing UI config is disabled and is not an AdSense approval. |
| **Mediavine Journey / Mediavine** | Mediavine's published requirements say Journey needs 5,000 sessions/month from the US, UK, Canada, Australia, Germany, France or Netherlands, original audience-first content and a domain at least four months old. Hungary is not in the listed geographies that qualify toward its session minimum. Full Mediavine requires at least $5,000 annual ad revenue plus other requirements. | Not a near-term route for a Hungary-first pilot unless qualifying international traffic and other criteria are demonstrated. |
| **Ezoic** | Ezoic's current help-center requirement says sites generally need 250,000+ monthly active users; its Incubator is selective and has no guaranteed admission. | Not suitable at low/unknown traffic. Its broader optimization/integration surface is excessive for a map product before a clear ad test. |
| **Setupad** | Public pages describe managed/self-serve ad operations but no stable public minimum or fixed publisher payout was verified in this review. Rates, onboarding, eligibility, and contract terms require a direct offer. | Re-evaluate only after material traffic and stable consent/performance instrumentation. Eligibility, rev-share, exclusivity, and termination terms remain **UNVERIFIED**. |
| **Affiliate: GetYourGuide** | Its official partner site advertises a minimum 8% commission rate and monthly payment. Eligibility details, conversion attribution, booking reversals, inventory coverage for each Hungarian city, and the precise commission base must be checked in the partner agreement. | Contextual links to relevant activities may fit event/place details. Do not copy its listings or event data based on affiliate membership. |
| **Affiliate: Booking.com** | The official program promotes qualified bookings through official affiliate networks. Its support information says accommodation commission depends on Booking.com revenue and a volume tier, and only eligible completed/materialised bookings qualify. It reports a €100 unpaid-balance threshold for normal payment. Exact starting rates depend on the current partner terms. | Useful only when a user is already considering accommodation; avoid generic banners or implying a neutral recommendation. Potentially high attribution lag and low early conversion. |
| **Ticketing: Eventim via Awin** | Eventim's partner page directs publishers to its Awin affiliate program. The specific program's geographic coverage, rate, attribution and eligibility are not established by that general page and must be read in Awin's current offer/terms. | Possible event-detail outbound link after verification. Not permission to copy Eventim event descriptions, images, dates or ticket inventory. |
| **Revive Adserver (self-hosted)** | The repository declares GPL-2.0; the official site lists v6.1.1 released 2026-12-16, with seven low-to-medium security fixes. GitHub's latest observed commit is `3bf6d14fc7c620ca00b3e9077d95b5181263206b` (2026-12-22). Official requirements describe PHP and MySQL or PostgreSQL support. Its own README says the GitHub source ZIP is not a release package; install official release packages only. | Mature, relevant to direct campaigns, but adds a separate PHP ad stack, database, patching, monitoring and security work. Do not add it for one pilot sponsor; consider after direct inventory and operational need justify it. |
| **OpenAdServer (GitHub: seanZhang414/openadserver)** | Repository README claims Apache-2.0 and offers a FastAPI/Python, PostgreSQL/Redis, Docker-style ad-serving prototype with impression/click/conversion endpoints. The checked LICENSE file is Apache-2.0, although GitHub API reports `NOASSERTION`; latest repository push observed was 2025-12-21, with no GitHub releases. | **Not recommended for production.** A year-old last push, no release history and no independent security/scale evidence are insufficient for serving or recording real campaigns. Reassess license and maintenance before any use. |

### Pricing, regional inventory and operations

- **Display CPM/CPC:** no provider's current public pages reviewed here disclose a guaranteed publisher net CPM/CPC for Momap or a dependable Hungary-only rate card. Advertiser-side media-market size is not publisher yield. The 2025 IAB Europe AdEx report, published 2026-07-08, says Europe reached €131bn digital ad spend (+10.5%); IAB Hungary reports Hungarian digital-market growth. These are aggregate market indicators, not forecasts or rates for this site.
- **Network eligibility:** Google AdSense is the only reviewed display option with no stated traffic minimum; content, account and policy approval still apply. The other managed-network thresholds/geography indicate that many alternatives are not a practical pilot solution. “No minimum” alone is not a product-quality reason to accept pop-under/push/interstitial formats.
- **Direct sales:** rate, fill and net income are not available until Momap interviews buyers and makes an offer. Use flat fixed-term sponsorship (not an invented CPM benchmark) to make the value and delivery measurable. Track the work required to sell, review, invoice and service each account.
- **Affiliates:** revenue is contingent on attributed, eligible, completed transactions and can be reversed or delayed. Booking.com's documented payment threshold is material for low volume. GetYourGuide's stated minimum commission is not evidence of Momap's conversion or effective revenue.
- **Ad operations:** programmatic tags need provider review, consent configuration, CSP/security review, responsive testing, invalid-traffic monitoring, payout/accounting and ongoing policy checks. A self-hosted server removes a SaaS fee, not hosting, maintenance, abuse, or privacy obligations.

## 3. Placement and UX specification

### Event-list sponsored card

Use the existing `/explore` result list, not the map. Render one paid card after at least five organic results, no more than one per 10 organic results, and never replace or reduce the organic result set. Exclude the card from the organic result count and all map features. Include a prominent `Hirdetés`/`Szponzorált` label in Hungarian, sponsor name, verified event date and location, image rights/alt text, and a clear destination action. If an event's underlying facts come from a third-party source, the sponsor relationship does not change those data rights.

```text
┌──────────────────────────────────────────┐
│ HIRDETÉS · A Momap partnere: [Szervező]  │
│ [event image]  [Esemény címe]             │
│                 [date] · [venue], Budapest│
│                 Részletek a szervezőnél → │
└──────────────────────────────────────────┘
```

Visual distinction should be a label, subtle border/background and sponsor line, not a deceptive imitation of editorial labels. The card remains a normal keyboard-focusable list item. Do not style its disclosure as a tiny badge hidden in metadata.

### Clearly marked promoted place

Promote a place in the results list and in the place's selected detail panel, not by buying a map pin. Keep organic ordering and filters unchanged. A promoted card can be surfaced in a separate sponsored module or a clearly labelled, separately ranked position. Include the business/advertiser and campaign context. The detail panel repeats the disclosure and identifies the relationship.

```text
┌──────────────────────────────────────────┐
│ SZPONZORÁLT HELY · [Vállalkozás neve]    │
│ [Place name]                              │
│ [category] · [neighborhood]               │
│ [short, approved description]             │
└──────────────────────────────────────────┘
```

### Limited desktop sidebar ad

An optional single native/display placement may appear in the results sidebar on wide desktop (recommend breakpoint `min-width: 1100px`) after filters and outside the map canvas. Reserve its exact dimensions before loading; make it non-sticky, non-interruptive, and label it `Hirdetés`. No additional sidebar unit on tablet/mobile. If the results pane cannot fit the creative without compressing usable cards, do not render it.

```text
Results / filters        Map
┌──────────────────┐     ┌────────────────────────┐
│ filters          │     │                        │
│ organic results  │     │   no ad overlay/pins   │
│                  │     │                        │
│ HIRDETÉS         │     │                        │
│ sponsor card     │     │                        │
│ organic results  │     │                        │
└──────────────────┘     └────────────────────────┘
```

### Optional detail-page placement

There is no standalone public POI/event detail route at this baseline; details are a selected-result panel. If a distinct detail page is introduced, allow one contextual sponsor/affiliate item below the primary event/place facts and before outbound links, clearly labelled, and never inside the title/date/venue block. Do not make a paid link look like the event's official ticket provider unless that claim is verified.

### Map-specific prohibitions and guardrails

- No paid map overlay, marker, cluster count, marker color/shape ambiguity, map-control adjacency, or paid influence on bounds, query results, filters, organic rank, or clustering.
- No paid pin-density increase. The map and organic list keep the same POI/event features; sponsored cards remain separate inventory and never alter marker data.
- No pop-ups, pop-unders, autoplay video/audio, forced interstitials, deceptive close buttons, sticky mobile overlays, or late-loading banners that move content.
- Preserve keyboard navigation, visible focus, screen-reader disclosure, reduced-motion support, tap targets and the current map/list toggle. Ensure ad content is not the only way to reach a place/event.
- Use fixed-size containers and image dimensions, lazy-load below-fold media, and load no third-party code before the corresponding consent and feature gates. Set a performance budget and compare Core Web Vitals against a measured pre-test baseline.

## 4. Privacy, disclosures and rights

This section identifies engineering requirements, not a country-specific legal opinion. Hungarian and Austrian counsel should review the final implementation, contracts, consent copy, invoicing and advertiser categories before activation.

1. **Cookie/device access and personal-data processing are distinct.** ePrivacy Directive Article 5(3), as implemented nationally, generally requires prior consent for storing/accessing non-essential information on terminal equipment. GDPR still applies to personal-data processing, including online identifiers and event logs; a lawful basis, transparency, minimization, retention, rights and processor/controller allocation must be assessed separately.
2. **Consent must be real and granular.** No pre-checked boxes, cookie wall, forced acceptance, or harder-to-find rejection. Provide equally clear accept/reject controls, vendor/purpose detail, a way to withdraw/change consent, and versioned evidence. The current Momap localStorage `marketing` flag is not an IAB TCF string or Google-certified CMP.
3. **Google has additional publisher rules.** For personalized ads in the EEA/UK/Switzerland, Google requires a Google-certified CMP integrated with IAB TCF. Its EU user-consent policy also requires disclosures and consent for cookies/local storage where legally required. Google's help content notes that non-personalized web ads can still use cookies/local storage; do not assume “non-personalized” means no consent or no storage. Confirm any limited/cookieless mode and its exact serving behavior before implementation.
4. **Hungary and Austria.** GDPR/ePrivacy apply in both. Austria's TKG 2021 §165(3) and DSB guidance address informed consent for technical storage/access beyond cookies; the DSB also distinguishes the telecommunications authority's enforcement role from personal-data complaints. Hungary's Act XLVIII of 2008 governs basic conditions and restrictions for commercial advertising, alongside applicable EU consumer/privacy rules. The NAIH is Hungary's supervisory authority; its public cookie notice is not a substitute for assessing Momap's own legal basis and disclosures. Check current national implementation and guidance at launch.
5. **Paid placement must be clear before interaction.** UCPD Annex I, point 11 bans paid editorial content that is not made clear; CJEU case C-371/20 explains the advertorial rule. Use a Hungarian disclosure (`Hirdetés`, `Szponzorált`) adjacent to the promoted item, not an English-only `#ad` or an ambiguous “partner” label. Identify the sponsor/payer where required.
6. **DSA scope must be assessed, not presumed.** If the service is an online platform within the DSA definition, Article 26 provides ad-transparency requirements, including who placed/paid for an ad and the main targeting parameters; its scope and any micro/small-enterprise exemption under Article 19 require a fact-specific legal check. Do not claim either blanket applicability or blanket exemption.
7. **Ad location targeting is sensitive in practice.** A map viewport or city choice can reveal location interests. Prefer broad, user-selected city/category context at request time, discard it after selection, and do not build a movement history, profile, fingerprint, or cross-site identifier. Treat IP addresses and click identifiers as potentially personal data; aggregate early, restrict access and set short retention.
8. **Content/data rights are independent.** A user's advertising consent does not grant Momap a license to copy third-party event descriptions, venue photos, ticket inventory, schedules or POI content. Verify access, extraction, storage, display, image and republication rights separately for every source and affiliate feed. Prefer sponsor-provided assets with written usage rights and source provenance.
9. **Advertiser suitability and consumer protection.** Create prohibited/restricted categories (including regulated products/services and targeting minors), ad review and complaint/takedown handling, substantiation for claims, current destination checks and local invoicing/tax review. Record the sponsor relationship and who approved it.

## 5. Optional advertising module design — not implemented

### Delivery and trust boundary

Keep the public app as a rendering client. A future ASP.NET API/admin module owns advertiser eligibility, campaign status, dates, budgets, creative approval, targeting, frequency limits and reporting. The client must never decide that an unapproved or expired campaign is eligible. `Ads:Enabled=false` and per-placement feature flags are server-side defaults; absent/invalid configuration means no ad response and no third-party script.

The API selects from approved campaigns using placement, explicit city/category, time window, budget and frequency rules. Organic search/map endpoints and ranking remain independent. A paid result is returned as a separately typed `SponsoredPlacement`, never as an ordinary POI/event entity with a hidden payment sort key.

### Proposed schema (design only; no migration)

| Entity | Important fields and invariants |
|---|---|
| `advertiser` | `id`, legal/display name, contact reference, status (`pending/approved/suspended/rejected`), verification evidence reference, created/updated timestamps. Never expose private contact/billing details publicly. |
| `campaign` | `id`, advertiser FK, name, state (`draft/pending/approved/scheduled/active/paused/completed/rejected`), `starts_at`, `ends_at`, currency, budget in minor units, optional impression/click cap, frequency cap, approval actor/time, audit version. Only approved + active + in-window + within-budget campaigns can serve. |
| `campaign_target` | Campaign FK plus allowlisted `city_id`, category and optional event/place kind. No raw coordinates, user profile, inferred precise location, or arbitrary query expression. Empty targeting must have explicit broad/default semantics. |
| `creative` | Campaign FK, format, locale, headline/body, image/media reference, alt text, CTA, validated destination, disclosure label, review state and asset-rights evidence. Text/URLs are escaped and validated; remote HTML/JS is never accepted. |
| `placement` | Stable key, allowed formats, responsive rules, feature flag and placement-specific cap. Initial keys: `landing_inline`, `explore_sponsored_result`, `explore_desktop_sidebar`, `detail_contextual`. |
| `ad_impression_aggregate` | Daily bucket by campaign, creative, placement, city and coarse device class; counts only, no durable user ID. No raw IP or precise viewport saved. Define internal visibility rule and deduplication semantics. |
| `ad_click_aggregate` | Same aggregate dimensions; short-lived, signed, single-use redirect token for attribution/deduplication. Never accept arbitrary open-redirect destinations. |
| `frequency_state` (optional) | Only if a frequency cap genuinely needs it: random first-party pseudonymous token, consent/legal-basis review, short retention and strict purpose limitation. Prefer session-only or campaign/day cap without cross-session identification. |
| `audit_event` | Actor, action, entity, timestamp, reason and before/after hashes or approved fields; append-only access-controlled evidence for approvals, pauses, edits and billing corrections. |

Use integer minor currency units, explicit currency, UTC instants, database constraints for campaign window/state, and concurrency-safe budget reservation/serving. Reporting totals should be reconstructible from bounded aggregate events. Define retention and deletion before collecting any event-level data. Do not create or alter EF migrations until the shared migration owner approves the schema and migration sequence.

### Proposed API contracts

Public responses contain only approved, in-window, deliverable placements and the minimum display fields:

```text
GET /api/v1/ads?placement=explore_sponsored_result&cityId={id}&category={key}
200 { placements: [{
  placementId, creativeId, campaignId, format, locale,
  sponsorName, disclosureLabel, headline, body, image, imageAlt,
  destinationUrl, expiresAt, impressionToken
}] }
```

- `GET /api/v1/ads` must fail closed to an empty placement list when disabled; it must not expose pending advertisers, budgets, private data, or campaign review notes.
- `POST /api/v1/ads/impressions` accepts a signed token and placement/visibility event; deduplicates replay and writes only the approved aggregate. Define viewability consistently and avoid counting offscreen cards as viewed.
- `GET /go/{signedToken}` records a valid click using a short-lived allowlisted destination and redirects safely; no client-supplied arbitrary `url`. If affiliate attribution requires a third-party identifier, disclose/gate it and review the partner terms first.
- Admin routes (example `/api/admin/advertisers`, `/api/admin/campaigns`, `/api/admin/creatives`, `/api/admin/reports`) require server-side Identity, role/organization scope, MFA assurance and audit. All approval and budget changes require authorization and concurrency checks.
- Do not put provider credentials, service-role keys, signing keys, or partner API secrets in Angular runtime config. Secrets belong in server-side secret storage.

### Admin UX and reporting

Extend the standalone admin only after a real API contract exists. Separate advertiser onboarding from campaign review. Give reviewers preview, disclosure/locale checks, destination and rights verification, date/budget validation, pause/reject reason, audit history and a safe “all advertising off” switch. Show booked budget, delivered/remaining caps, aggregate views, clicks and click-through rate with date range and attribution caveats; do not imply view-through conversions without a lawful, verified measurement method. Demo fixtures must be visibly labelled and isolated from production campaigns.

### Fraud, safety and controls

- Server-side state machine and budget/cap checks; campaign/creative approval before serving; kill switch global and placement-level.
- Signed, short-lived, one-use delivery/click tokens; idempotency; basic rate limits; bot/replay/anomaly flags; no fingerprinting or covert tracking.
- Validate advertiser, creative assets, rights, destination HTTPS, redirects, file type/size, malware and prohibited content. Serve image assets from controlled storage, not arbitrary remote HTML.
- Keep sponsor IDs out of organic ranking, scoring and map queries; reject attempts to buy a preferred editorial order.
- Redact personal data from logs. Retain detailed security events only as long as needed for fraud/security review; keep commercial reporting aggregated.
- Provide user reporting/complaint route, campaign pause, correction log and clear ad labeling if an advertiser or event changes.

## 6. Illustrative revenue sensitivity (not a forecast)

There is no verified Momap audience or advertiser demand. The figures below are **explicit scenario inputs only**, not sourced Hungarian publisher averages, a quote, or promised earnings. They are intentionally shown to illustrate why the first phase should test direct willingness-to-pay rather than assume scale.

### Display CPM sensitivity

Formula: `monthly pageviews / 1,000 × 0.6 ad opportunities/pageview × filled fraction × assumed publisher net CPM`. The 0.6 opportunity factor, fill and net eCPM inputs are illustrative and unverified. Amounts are gross to Momap before tax, support, consent/ops costs or any non-network expense.

| Monthly pageviews | Low: 20% fill × €0.50 net CPM | Middle: 40% × €1.50 | High: 60% × €3.00 |
|---:|---:|---:|---:|
| 10,000 | €0.60 | €3.60 | €10.80 |
| 50,000 | €3.00 | €18.00 | €54.00 |
| 250,000 | €15.00 | €90.00 | €270.00 |

These are not eCPM claims; the assumed net CPM inputs have not been independently benchmarked. Actual revenue can be lower, including zero due to no fill, blocked ads, consent, invalid traffic, policy or eligibility.

### CPC/CPA sensitivity

- At 10,000 pageviews, the same assumed 0.6 opportunities/pageview yields 1,200–3,600 filled impressions at 20–60% fill. With an **assumed** 0.2–1% click rate and **assumed** €0.05–€0.30 publisher CPC, the arithmetic range is about €0.12–€10.80. None of those rate inputs is verified for Momap or Hungary.
- Affiliate example: 10,000 pageviews × assumed 1% outbound click rate = 100 clicks; assumed 1–3% completed eligible bookings gives 1–3 bookings. If each eligible basket were €50–€100 and an 8% commission applied to that exact base, the modeled result is €4–€24 before cancellations, attribution loss, payout threshold, tax or operating cost. The 8% is based only on GetYourGuide's advertised minimum; basket size, completion, commission basis and Momap eligibility are assumptions, not facts.
- Direct sponsor: use `number of completed sponsor agreements × negotiated fixed fee – sales/creative/support/invoicing costs`. No market rate was verified. Ask actual Budapest and Debrecen businesses for willingness-to-pay and define a test price after interviews; do not publish a rate card from this scenario table.

For a transparent **illustration only**, if the owner later chose a €100/4-week pilot fee (not a researched market price), zero/one/three sold campaigns would produce €0/€100/€300 gross for that period before sales, creative, support, accounting and tax costs. Replace this input with buyer interviews and actual signed offers.

### Revenue/effort comparison

| Option | Low-traffic upside | Main cost / threshold | Recommendation |
|---|---|---|---|
| Direct sponsor | Potentially meaningful single fixed fee if a local buyer values the audience; zero until sold. | Highest manual sales, review, contracting and invoicing effort. | First experiment. |
| Affiliate | Small and highly variable; delayed eligible conversion, high cancellation/attribution sensitivity. | Partner approval, link disclosures, attribution, terms and privacy review. | Add selectively to high-intent detail links only. |
| AdSense/display | At low HU traffic, illustrative scenarios are only cents/single-digit euros per 10k pageviews; actual may be zero or differ substantially. | Consent/CMP, quality approval, third-party script, policy/invalid-traffic, layout/performance and accounting. | Defer until traffic and consent are measured. |
| Managed network | Potential improved optimization only at eligible scale; no guaranteed rate. | Threshold/geography, contract and integration. | Reassess when verified traffic meets current published terms. |
| Self-hosted ad server | No per-impression vendor dependency for direct campaigns, but revenue still requires sold inventory. | Separate PHP/database service, patching, monitoring, abuse and reporting. | Avoid until operations require it. |

## 7. Minimal first experiment and phased rollout

**Experiment proposal only; not authorized or activated by this document.**

1. **Readiness (owner-approved):** verify legal entity, local advertising/invoice rules, advertiser category policy, source and image rights, privacy notice, event accuracy, and campaign terms. Record a 28-day no-ad baseline for discovery completion, card engagement, map interaction, CLS/LCP, error rate and complaints. If suitable data or rights are missing, do not run.
2. **Buyer discovery:** interview 5–10 Budapest/Debrecen venues, event organizers or tourism partners. Test a flat 4-week offer and ask about budget, measurable outcome and content/assets. This is research, not a committed rate card.
3. **One campaign:** if a buyer and all approvals exist, serve one sponsor-provided event/place card in one city, after five organic results, max one per 10 organic results. No ad network, map marker, personal targeting, third-party script, or copied content. Clearly label it and keep organic list/map invariant.
4. **Measurement:** aggregate eligible card impressions and sponsor-link clicks using first-party, short-lived, no-cookie tokens if counsel confirms the design. Separate this from user analytics and do not persist IP addresses or viewport traces. Record campaign delivery and advertiser outcome without tracking an individual across sites.
5. **Decision gate:** compare to the baseline. Proposed guardrails: no unlabelled placement; zero ad-driven map/ranking changes; no measurable layout shift attributable to insertion; no material degradation (predefine e.g. >5% relative drop in organic engagement with enough observations); no unresolved privacy complaint; advertiser confirms value. If sample size is too small, report inconclusive and keep ads off rather than infer success.

**Phases**

- **P0 — Discovery/research:** complete this proposal, measure audience and talk to local buyers. No code or services.
- **P1 — Direct native sponsor:** implement only after an approved API contract and legal review; one placement, explicit disclosure, one advertiser/city, manual approval and kill switch.
- **P2 — Partner/affiliate links:** only for relevant, approved inventory, with country-specific disclosure and partner tracking/privacy assessment; never treat membership as a data license.
- **P3 — Contextual display:** evaluate AdSense only after content readiness, verified traffic, approved CMP, script/CSP/performance test and policy review. Ads remain outside the map.
- **P4 — Scale:** revisit campaign self-service, more cities and a server such as Revive only when sponsor ops and demand justify the cost. No automated nationwide insertion before trust, rights and moderation capacity exist.

## 8. Prioritized implementation backlog

| Priority | Work item | Acceptance evidence / dependencies |
|---|---|---|
| P0 | Collect real traffic and geography baseline; interview local advertisers; confirm legal entity, advertising disclosure, contracts, invoices and prohibited categories. | Dated metrics and interview notes; owner/legal approval. No tracking beyond existing approved analytics. |
| P0 | Resolve consent architecture: purposes, vendors, reject/withdraw, records, CMP choice, EEA/Austria/Hungary text, script gating. | Legal review; automated pre-consent network/storage test. Current localStorage flag is not accepted as a CMP. |
| P1 | Approve shared campaign API/schema and migration ownership. | Reviewed contract; additive migration plan; no collision with DataEngine/shared migration history. |
| P1 | Implement server campaign state, advertiser approval, creative review, city/category targeting, schedule, cap, budget, audit and global/placement kill switches. | API tests for unauthorized, unapproved, expired, over-cap, cross-tenant and concurrent budget cases. |
| P1 | Build Angular sponsored card and admin campaign UI using real APIs. | Browser tests for explicit Hungarian disclosure, keyboard/screen-reader labels, empty/error states, fixture isolation and no rank/map changes. |
| P1 | Privacy-minimized aggregate impression/click measurement. | DPIA/legitimate-basis review as applicable, short retention, replay/abuse tests, no persistent user identifier. |
| P1 | Run one direct-sold pilot only after all approvals. | Written sponsor consent/rights, campaign report, baseline comparison, decision on pause/iterate. |
| P2 | Add contextual affiliate outbound links for approved partner inventory. | Current program terms, clear disclosure, cancellation/payout and attribution tests; content rights separately proven. |
| P2 | Evaluate AdSense/CMP eligibility and isolated performance prototype. | Provider approval, CMP vendor configuration, consent/revocation tests, CSP, no pre-consent calls, reserved layout and Core Web Vitals comparison. |
| P3 | Reassess managed ad networks or Revive. | Verified traffic and buyer demand, security/contract review, total-cost/operations decision, separate host/database and incident owner. |

## 9. Risks and open questions

| Risk | Mitigation / unresolved evidence |
|---|---|
| Revenue is too small to justify engineering/consent costs. | Measure real traffic and buyer demand first; use scenarios as sensitivity only. |
| Paid placement undermines trust or corrupts discovery. | Disclose directly, cap frequency, keep organic ranking and map untouched, retain audit trail and user feedback. |
| Map overlays or paid pins cause clutter, accidental clicks or perceived ranking bias. | Do not render ads on the map in the first release; no ad near map controls. |
| Legal basis/CMP is inadequate or consent is dark-patterned. | Current consent service is insufficient; legal review and certified CMP/vendor-specific records before any Google personalization. |
| Third-party scripts degrade mobile performance or expose data. | Feature-flag and consent-gate, CSP review, fixed-size containers, network and CWV tests, remove vendor promptly if regressions. |
| User consent is incorrectly treated as event-data rights. | Keep provenance/access/extraction/storage/republication checks separate from advertising consent and affiliate contracts. |
| Affiliate conversion, commission, geography or payout claims are wrong/outdated. | Verify each partner's current offer and specific written terms before linking; do not guarantee revenue. |
| Ad fraud, invalid traffic, click replay or overspend. | Server-side signed tokens, idempotency/rate limits, aggregate anomaly detection, budget reservations and campaign pause. |
| Self-hosted server expands attack surface and operational burden. | No Revive/OpenAdServer deployment now; threat model, patch SLA, backups, logs and separate service owner required first. |
| Hungarian/Austrian advertising, consumer, invoicing, VAT or restricted-products rules are missed. | Local legal/accounting review and advertiser-category controls before accepting payment. |
| DSA applicability/exemptions are misclassified. | Counsel to classify Momap service, size and Article 19 exemption; implement Article 26-level disclosures as product baseline regardless. |
| Source content or image license does not permit commercial reuse. | Rights clearance by source and asset, sponsor-supplied licensed creatives; no scraping based on consent or affiliate access. |

## 10. Source register

Sources were reviewed on **2026-12-23**. Live terms can change; re-open them before implementation. “Official” means the source is the vendor, regulator, court, legislature, project, or industry body rather than a third-party rate blog. The web search tool returned indexed excerpts for the linked official pages, but direct page retrieval failed because DNS lookup was unavailable in this environment; consequently, verify the full current terms and legal text before applying or activating anything.

### Momap implementation evidence

1. PR #29 / release candidate, exact inspected commit: `8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e` (open draft PR; base PR #28 remains separate).
2. `apps/frontend/src/app/app.routes.ts` — public landing, `/explore`, `/g/:slug`, access and legal routes.
3. `apps/frontend/src/app/features/landing/landing.component.html` and `.scss` — navigation, category/inspiration cards, partner CTA, current ad slot locations and responsive layout.
4. `apps/frontend/src/app/features/explore/explore.component.html`, `.ts`, `.scss` — viewport results, sponsored labels, sidebar detail, list/map split and mobile mode.
5. `apps/frontend/src/app/shared/ads/ad-slot.component.ts`, `apps/frontend/src/app/core/config/ads.config.ts` — inert UI component, disabled configuration and consent input.
6. `apps/frontend/src/app/core/privacy/consent.service.ts` — local analytics/marketing choice only; no vendor/TCF CMP implementation.
7. `docs/outputs/MOMAP-ADS-009.md` — prior disabled landing-slot evidence and its activation prerequisites.

### Advertising providers / commercial networks

8. Google AdSense eligibility, original-content/site-readiness, program policies and placement rules:
   - https://support.google.com/adsense/answer/9724?hl=en
   - https://support.google.com/adsense/answer/7299563?hl=en
   - https://www.google.com/adsense/policies
   - https://support.google.com/adsense/answer/1346295
9. Google publisher CMP and EEA/UK/Switzerland rules:
   - https://support.google.com/adsense/answer/11546682?hl=en
   - https://support.google.com/adsense/answer/9804260?hl=en
10. Mediavine application requirements, including Journey geography/session threshold and full-program revenue requirement: https://www.mediavine.com/application-requirements/
11. Ezoic eligibility: https://support.ezoic.com/kb/article/getting-started-ezoics-requirements?lang=en_US
12. GetYourGuide official affiliate/partner program: https://partner.getyourguide.com/
13. Booking.com official affiliate program and support:
   - https://www.booking.com/affiliate-program/v2/terms-and-conditions.en-gb.html
   - https://affiliates.support.booking.com/kb/s/article/Commission-and-Payments
14. Eventim partner program and Awin publisher terms:
   - https://www.eventim.de/campaign/en/eventim-partner/?affiliate=TMT
   - https://www.awin.com/us/publisher-terms
15. Setupad public FAQ (offer/integration descriptions; no verified publisher floor/rate from this page): https://setupad.com/faqs/

### Open-source ad-serving projects

16. Revive Adserver GitHub repository/license/activity: https://github.com/revive-adserver/revive-adserver (GPL-2.0; latest observed commit `3bf6d14fc7c620ca00b3e9077d95b5181263206b`, 2026-12-22).
17. Revive Adserver v6.1.1 release note (official; published 2026-12-16): https://www.revive-adserver.com/blog/revive-adserver-v6-1-1-released/
18. Revive official requirements and download channel:
   - https://www.revive-adserver.com/support/requirements/
   - https://www.revive-adserver.com/download/
19. OpenAdServer repository, README and Apache-2.0 `LICENSE`: https://github.com/seanZhang414/openadserver (latest observed push 2025-12-21; no GitHub releases; API license metadata `NOASSERTION` despite the checked license text).

### Law, privacy, disclosure and market context

20. ePrivacy Directive 2002/58/EC, Article 5(3): https://eur-lex.europa.eu/eli/dir/2002/58/2009-12-19/eng
21. GDPR Regulation (EU) 2016/679: https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng
22. EDPB Guidelines 05/2020 on GDPR consent: https://www.edpb.europa.eu/documents/guideline/guidelines-052020-on-consent-under-regulation-2016679_en
23. CJEU Planet49, C-673/17 (active consent; no pre-ticked boxes): https://curia.europa.eu/juris/liste.jsf?num=C-673/17
24. Unfair Commercial Practices Directive and paid editorial content:
   - European Commission overview: https://commission.europa.eu/law/law-topic/consumer-protection-law/unfair-commercial-practices-and-price-indication/unfair-commercial-practices-directive_en
   - Annex I point 11 interpretation, CJEU C-371/20: https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX%3A62020CJ0371
25. Digital Services Act Regulation (EU) 2022/2065, notably Articles 19 and 26: https://eur-lex.europa.eu/eli/reg/2022/2065/oj/eng
26. Austrian TKG 2021 §165 (RIS consolidated law, version dated 2026-12-07): https://www.ris.bka.gv.at/NormDokument.wxe?Abfrage=Bundesnormen&Gesetzesnummer=20011678&FassungVom=2026-12-07&Paragraf=165
27. Austrian Data Protection Authority FAQ on cookies and TKG 2021 §165(3): https://dsb.gv.at/faqs/datenschutz-cookies
28. Hungary Act XLVIII of 2008 on commercial advertising (National Legislation Database): https://njt.jog.gov.hu/jogszabaly/2008-48-00-00
29. Hungarian NAIH authority and notices: https://www.naih.hu/tajekoztatok
30. IAB Hungary / IAB Europe 2025 AdEx market publication (published 2026-07-08): https://iab.hu/2026/07/08/megjelent-a-2025-os-adex-riport-az-europai-digitalis-piacrol/

## Evidence summary and next owner actions

- **VERIFIED:** reviewed UI structure and disabled-ad hooks at the exact PR #29 head; provider policy/eligibility and legal-source claims are scoped to the linked sources; Revive tag/release and repository activity checked; OpenAdServer license file, last push and lack of releases checked.
- **INFERRED:** direct sponsorship is the best low-traffic first revenue hypothesis; any specific buyer demand, tested price, ad yield, click rate, affiliate conversion, campaign effect or UX impact.
- **UNVERIFIED:** actual Momap analytics, advertiser demand, current eligibility/approval, local advice, traffic-derived rates, affiliate country terms, campaign source/creative rights and live ad integration.
- **NOT DONE:** no implementation, migration, production/staging change, provider application, purchase, deployment, advertising activation, or use of live user tracking.
- **Next:** owner reviews this proposal; obtain legal/accounting and source-rights sign-off; collect baseline audience data; interview local advertisers; only then authorize a separate implementation task. Keep ads disabled and do not merge this research branch without review.
