# Implement named cache policies as IOutputCachePolicy on the built-in output cache

Status: accepted (generated, pending human review)

## Context

The ASP.NET Core output cache leaves every endpoint to decide what to vary by, when to refuse caching (authorization, cookies, status codes) and how to invalidate related entries. Its default policy is internal, so safe defaults cannot be reused, and tags are plain strings that every caller must build correctly. The library must not ship its own store, and the project file is fixed with the ASP.NET Core shared framework arriving through Microsoft.AspNetCore.OpenApi.

## Decision

Provide named policies registered through AddCachePolicies that implement IOutputCachePolicy directly and are added to OutputCacheOptions by name. The policy enforces the safe defaults itself: GET and HEAD only; no Set-Cookie and status 200 only; refusal of Authorization or authenticated requests unless VaryByUser, which keys on a SHA-256 hash of the user identifier. Tags come from TagTemplate placeholders resolved from route values, with fixed size limits. Invalidation goes through ICacheInvalidator over IOutputCacheStore.EvictByTagAsync, and InvalidateOnSuccess is a minimal API endpoint filter that registers an OnStarting callback and evicts when the status is 2xx. Failures use the BCL exceptions the specification names (InvalidOperationException, ArgumentOutOfRangeException, ArgumentException) instead of a library exception hierarchy.

## Consequences

The cache storage, locking and serialization stay in the framework, so a distributed store works by registering any IOutputCacheStore. Safe behaviour is explicit and covered by pipeline tests on the real middleware. The policy depends on the public IOutputCachePolicy and OutputCacheContext surface, so framework changes there need a library update. InvalidateOnSuccess works on minimal API endpoints only and evicts before the body is sent. Without a library base exception there is no machine-readable error code; callers catch the standard exception types.
