# Testing

## Running

```sh
dotnet test Library.sln                # xUnit and FsCheck tests
dotnet run --project scripts/Check --  # every gate, as CI runs it
```

## Test files

All tests are in `tests/`, namespace `Trysac.AspnetOutputCachePolicies.Tests`:

- `CachePolicyValidationTests.cs`: argument and option validation of policies (for example `ExpireAfter` bounds and template limits).
- `InvalidationTests.cs`: `ICacheInvalidator` and `InvalidateOnSuccess` behaviour for 2xx and non-2xx responses.
- `PipelineTests.cs`: request flow on a real pipeline with `Microsoft.AspNetCore.TestHost` (caching of repeated GET requests, method and status rules, cookies, per-user separation).
- `ReadmeExampleTests.cs`: runs the README example against the test server.
- `TagTemplateTests.cs`: parsing and resolution of tag templates.
- `TagTemplatePropertyTests.cs`: FsCheck property tests of tag template invariants.
- `RecordingStore.cs` and `TestApp.cs`: test helpers (an `IOutputCacheStore` that records calls, and a minimal test application).

## Policy

- Tests exercise the public API and assert returned values, thrown exceptions and their messages.
- Property tests (FsCheck) state invariants of tag templates.
- Tests use no network and no wall clock.

## Coverage

Line coverage of the library is measured by coverlet; the gate fails below 80 %.

## Layout

Tests live in `tests/`. Fixtures, if any, go in `tests/fixtures/` and are read from `AppContext.BaseDirectory`.
