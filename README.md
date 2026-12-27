# aspnet-output-cache-policies

[![CI](https://github.com/Trysac/u509-aspnet-output-cache-policies/actions/workflows/ci.yml/badge.svg)](https://github.com/Trysac/u509-aspnet-output-cache-policies/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Output cache policies for ASP.NET Core with tag invalidation, per-user safety and variation by query, header and route values.

The built-in output cache leaves the hard decisions to each endpoint: what to vary by, when to refuse, and how to invalidate a group of entries. This library provides named policies with safe defaults and tags built from route values. It runs on top of the built-in output cache middleware and does not store responses itself.

## Install

The package is not published to a registry. Install it from the repository (.NET 10):

```bash
git clone https://github.com/Trysac/u509-aspnet-output-cache-policies
dotnet add <your project> reference u509-aspnet-output-cache-policies/src/Library.csproj
```

The library depends on the package `Microsoft.AspNetCore.OpenApi`, which brings in the ASP.NET Core shared framework. The library does not generate OpenAPI documents.

## Usage

```csharp
using Trysac.AspnetOutputCachePolicies;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCachePolicies(b => b.Add("products", p => p.WithTags("product:{id}").VaryByQuery("page").ExpireAfter(TimeSpan.FromMinutes(5))));
var app = builder.Build();
app.UseOutputCache();
app.MapGet("/products/{id}", (string id) => $"product {id}").CacheOutput("products");
app.MapPut("/products/{id}", (string id) => Results.NoContent()).InvalidateOnSuccess("product:{id}");
app.Run();
```

### Policy options

| Call | Effect |
|---|---|
| `WithTags("product:{id}")` | Tags the stored response; `{id}` is filled from the route (`/products/7` stores `product:7`). A missing route value throws `InvalidOperationException` (`route value 'sku' was not found`). |
| `VaryByQuery("page")` | Only `page` varies the entry; other query parameters are ignored. Without it, every query parameter varies the entry. |
| `VaryByHeader(...)`, `VaryByRouteValue(...)` | Vary the entry by the named headers or route values. |
| `VaryByUser()` | Caches authenticated requests per user; the user identifier is hashed (SHA-256) inside the key. Authentication must run before `UseOutputCache()`. |
| `ExpireAfter(duration)` | Entry lifetime. Zero, negative or above 365 days throws `ArgumentOutOfRangeException`. |

Safe defaults: only `GET` and `HEAD` are cached; a response with `Set-Cookie` or a status other than `200` is never stored; a request with an `Authorization` header or an authenticated user is not cached unless the policy calls `VaryByUser()`.

### Invalidation

`ICacheInvalidator.InvalidateAsync("product:7")` evicts every entry with that tag. `InvalidateOnSuccess("product:{id}")` on a minimal API endpoint evicts the resolved tag when the response starts with a 2xx status; any other status leaves the entries in place.

### Errors and limits

- Template length: 256 characters; placeholder name: 64; resolved tag: 512 (longer tags disable caching for that request).
- Tag templates per policy: 16. Vary names per list: 32, each up to 128 characters.
- Policies per builder: 256.
- Invalid arguments throw the standard .NET exceptions `ArgumentOutOfRangeException`, `ArgumentException` and `InvalidOperationException`.

## Why not the built-in `OutputCachePolicyBuilder`

The framework builder requires each endpoint to spell out its vary rules and invalidation, and it offers no tag templates built from route values. This library moves those decisions into named, testable policies.

## How to verify

```bash
dotnet restore Library.sln --locked-mode
dotnet test Library.sln
dotnet run --project scripts/Check --
```

No test uses the network.

## Security

See [docs/SECURITY.md](docs/SECURITY.md) for the threat model and its limits.

## License

MIT. See [LICENSE](LICENSE).
