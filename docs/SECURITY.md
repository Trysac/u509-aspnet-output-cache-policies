# Security

## Threat model

The library decides what may be stored in a shared server-side cache, so its main risks are serving one user's response to another and serving stale data after a change.

### Defended

| Threat | Mitigation |
|---|---|
| A response for one user is served to another | Requests with an `Authorization` header or an authenticated principal are not cached by default. With `VaryByUser()` the key includes a SHA-256 hash of the user identifier. |
| Session cookies stored in the cache | A response with `Set-Cookie` is never stored. |
| Error pages or redirects served as fresh content | Only status 200 is stored. |
| Unsafe methods answered from the cache | Only GET and HEAD are cached. |
| Cache flooding through long route values | Resolved tags longer than 512 characters disable caching for the request; templates, names and policy counts have fixed limits. |
| Stale data after a write | `InvalidateOnSuccess` evicts the tags when a 2xx response starts; `ICacheInvalidator` evicts on demand. |
| Input echoed in errors | Messages do not echo template text; only route value names appear. |

### Not defended

- Personalised responses that depend on cookies without authentication are not detected; do not place such endpoints behind a policy.
- Authentication must run before `UseOutputCache()` for `VaryByUser()` to see the principal.
- The cache store is process-local unless a different `IOutputCacheStore` is plugged in; invalidation reaches only the store the application uses.

Report vulnerabilities as described in the root `SECURITY.md`.
