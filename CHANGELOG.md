# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Added named ASP.NET Core output cache policies (`AddCachePolicies`, `CachePolicyBuilder`) with route-value tags, `VaryByQuery`/`VaryByHeader`/`VaryByRouteValue`/`VaryByUser`, `ExpireAfter`, safe defaults, `ICacheInvalidator` and `InvalidateOnSuccess`.
- Initial project structure from the factory utility template.
