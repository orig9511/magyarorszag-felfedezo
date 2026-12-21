# Phase 06 decisions

- Use ASP.NET Core Identity with EF Core persistence; do not implement password or MFA cryptography by hand.
- Use the existing Momap user/membership/organization model as the application authorization source; check both role and organization scope server-side.
- Require authenticator-app MFA for privileged users, secure cookies with antiforgery, server-side revocable sessions, login throttling, and audit.
- Do not add `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.15` until the mandated dependency advisory scan has been completed and reviewed.
- Do not expose admin routes or create a disconnected admin UI placeholder while real authentication is blocked.
