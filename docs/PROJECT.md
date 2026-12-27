# Project record

## Objective

Provide named output cache policies for ASP.NET Core with tag invalidation, per-user safety, and variation by query, header and route values, so that each endpoint does not have to decide these rules on its own.

## Scope

- In scope: named policies registered with `AddCachePolicies`; `WithTags` templates resolved from route values; `VaryByQuery`, `VaryByHeader`, `VaryByRouteValue`, `VaryByUser`, `ExpireAfter`; `ICacheInvalidator`; the `InvalidateOnSuccess` endpoint filter.
- Out of scope: a distributed cache store (any `IOutputCacheStore` can be plugged in, but none is provided), client-side cache headers, and a cache for Blazor.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 1077023 / 129465    |
| Hours (human)           | pending measurement |
| Cost (USD)              | 1.5646              |
