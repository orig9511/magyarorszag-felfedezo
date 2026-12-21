# Momap market intelligence — review protocol and Braxby
**2026-12-21; preliminary desktop source review, not a usability trial.**
## Braxby.com — competitor signal
Braxby positions itself as personalized trip/concert/event discovery: official concert-alerts page indicates a trip present in the user's calendar can trigger monitoring for destination city/dates; support information mentions ticketing/event sources and personal account connections. BraxbyBot in Cloudflare Radar is described as reading **public event calendars** to tell trip-planning users what is happening nearby. It uses signed Web Bot Auth requests and reference-style source links according to Radar. See https://braxby.com/concert-alerts , https://braxby.com/support , https://radar.cloudflare.com/de-de/bots/directory/braxbybot .
**Verification level:** source excerpts/Cloudflare bot directory confirmed, primary braxby pages not fully interactively inspected; feature depth, Hungarian coverage, price, adoption, accuracy **UNVERIFIED**. Do not claim stronger facts.
## Implications
1. Competitor validates interesting intersection of trip context × event freshness; NOT proof of demand for the Hungarian Momap model.
2. Differentiation proposed: explicit map-first Hungarian geography, published attribution, date/venue reliability, dedupe, local/county discovery, transparent freshness, partner moderation, offline-ish snapshot stability. Do not copy personalized-email/calendar access for MVP.
3. Candidate backlog after Phase07: travel date-based proactive discovery, privacy-first event notifications, saved itinerary. All require opt-in and demand validation.
4. Data acquisition cannot rely on unrestricted scraping; prioritize official open datasets, partner opt-in, feeds with permission; transparent source policy.
## Weekly reports gate
The user has a weekly Momap market report automation; its **full archive was not available** to this planning run. Do NOT say these reports were reviewed or their ideas accepted. Future agent may only incorporate individual proven ideas via `IDEA-REGISTER.md`: source URL,date,claim, licensing/access evidence, user value, effort/cost, risk, decision ACCEPT/DEFER/REJECT, phase, owner. Changes to agreed MVP require ADR, phase budget, tests; no silently growing Phase01–07.
## Working ideas needing validation
Public Overture Maps / OSM POI compatibility and licence, public HU events open data, source staleness display, bad POI report, QR guest guide, venue partnerships, ad disclosure, white label later. **Status:** hypothesis/backlog not approved implementation unless a phase explicitly names it.
