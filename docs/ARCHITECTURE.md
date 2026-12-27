# Architecture

`Trysac.AspnetOutputCachePolicies` adds named policies, tag templates and per-user safety to the output cache middleware that ships with ASP.NET Core. It does not store anything itself.

## Components

| Type | Role |
|---|---|
| `CachePolicyBuilder` | Collects named policies inside `AddCachePolicies` (`Add(name, configure)`). Limit: 256 policies. |
| `CachePolicyOptions` | Fluent configuration of one policy: `WithTags`, `VaryByQuery`, `VaryByHeader`, `VaryByRouteValue`, `VaryByUser`, `ExpireAfter`. |
| `NamedCachePolicy` (internal) | The `IOutputCachePolicy` registered in `OutputCacheOptions` under the policy name. |
| `TagTemplate` | Parses `product:{id}` and resolves it against route values. |
| `ICacheInvalidator` | Evicts a tag through `IOutputCacheStore.EvictByTagAsync`. |
| `InvalidateOnSuccess` | Endpoint filter for minimal APIs that evicts tags after a 2xx response. |

## Request flow

1. `CacheRequestAsync` allows the cache only for GET and HEAD, then applies the identity rules: an `Authorization` header or an authenticated principal disables the cache unless the policy varies by user.
2. Tag templates are resolved from `HttpRequest.RouteValues`. An unknown value throws `InvalidOperationException`. A resolved tag longer than 512 characters disables caching for that request.
3. The vary rules are set: all query keys by default, only the named keys with `VaryByQuery`, plus headers, route values and the hashed user.
4. `ServeResponseAsync` refuses to store a response that has `Set-Cookie` or a status other than 200.

## Decisions

- The policy implements `IOutputCachePolicy` directly rather than wrapping `OutputCachePolicyBuilder`, so the safe defaults are explicit and testable.
- The user is identified by the `NameIdentifier` claim, then `sub`, then the identity name, and hashed with SHA-256 before it enters the cache key.
- `InvalidateOnSuccess` registers an `OnStarting` callback from an endpoint filter. The status code is final when the response starts, so entries are evicted before the client receives the 2xx.
- Errors are the standard .NET argument and operation exceptions; messages contain route value names and never the input text.

## Limits

| Limit | Value |
|---|---|
| Template length | 256 characters |
| Placeholder name | 64 characters |
| Resolved tag | 512 characters |
| Tag templates per policy | 16 |
| Names per vary list, name length | 32, 128 |
| Policies per builder | 256 |
| Maximum expiration | 365 days |

The entry store and its eviction policy belong to the `IOutputCacheStore` in use (the in-memory store of ASP.NET Core by default).
