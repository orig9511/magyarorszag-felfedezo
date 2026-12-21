# Phase 03 decisions

1. **Keep the API read-only and public.** No management/write endpoints were added in this phase; admin authorization remains a later phase concern.
2. **Preserve frontend compatibility.** The existing `/api` aliases keep their response shape while canonical `/api/v1` endpoints expose bounded pagination contracts.
3. **Do not substitute synthetic geography for official boundaries.** Test fixtures remain explicitly synthetic; production acceptance depends on licensed source data and provenance.
4. **Use a controlled local map fallback without claiming remote success.** OpenFreeMap style resolution failed with `ERR_NAME_NOT_RESOLVED`; verify provider reachability and terms before marking map delivery successful.
5. **Continue independent work with Phase 03 PARTIAL.** The remaining known issues are explicitly reported; no external blocker or unverified integration is represented as passing.
