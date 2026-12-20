# Changelog

All notable changes to **SkyWebFramework.Results** are documented in this file.

## [1.1.0] - 2026-12-20

### Added
- Minimal API support: `ToHttpResult()` and `ToProblemHttpResult()` for generic, non-generic and paged results.
- RFC 7807 `ProblemDetails` responses: `ToProblemDetails()` extension methods.
- Custom HTTP status code mapping with `ResultStatusCodes.Register()`, `Unregister()` and `ResetToDefaults()`.
- Built-in status mappings for `BAD_REQUEST` (400), `TOO_MANY_REQUESTS` (429), `RATE_LIMIT_EXCEEDED` (429), `SERVICE_UNAVAILABLE` (503), `INTERNAL_ERROR` / `SERVER_ERROR` / `EXCEPTION` (500).
- `MapAsync` and `BindAsync` on `EasyResult<T>`.
- `CancellationToken` support in `RetryExecutor.ExecuteWithRetryAsync` and `PerformanceTracker.TrackAsync`.
- `RetryPolicy.ShouldRetryResult`, `MaxDelay` and `UseJitter` options.
- `IsSuccess`, `IsFailure` and factory methods on `EasyPagedResult<T>`, `EasyResultWithWarnings<T>`, `EasyResultWithMetrics<T>` and `EasyResultWithContext<T>`.
- `WithTraceId` overloads for non-generic, paged, warning, metrics and context results.
- `ToActionResult` and `ToHttpResult` success status code overload for paged results.
- Failed requests return a status code by error priority so mixed error lists are deterministic.
- XML documentation on core public APIs.

### Fixed
- `Map`, `Bind` and `Match` treated a successful result with `null` data as a failure. They now check `Success` only.
- `Exception.ToError()` no longer includes the stack trace by default. Pass `includeStackTrace: true` to include it.
- `EasyResultWithContext.FromHttpContext` no longer exposes sensitive headers. `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie`, `X-API-Key` and `X-Auth-Token` are replaced with `[REDACTED]`.
- `PageInfo.Create` no longer divides by zero when page size is 0 or negative. Values are clamped to valid ranges.
- `WarningSeverity` now serializes as a string (`"Low"`, `"Medium"`, `"High"`).
- `ResultPipeline.Transform` now preserves `TraceId` and `Message`.
- `ResultPipeline.OnError` now captures exceptions thrown by the error handler.
- `RetryExecutor` now runs compensation for thrown exceptions too, not only for failed results.
- `Fail` factories now copy error lists so later list changes do not affect the result.

### Changed
- Target both .NET 8.0 and .NET 9.0 using the ASP.NET Core shared framework instead of old ASP.NET Core 2.3 packages.
- Expanded unit tests from 4 to 60+ cases.

## [1.0.4] - 2026-12-05

### Changed
- Added CHANGELOG.md, CONTRIBUTING.md, and SECURITY.md open-source documentation.

## [1.0.3] - 2026-12-01

### Changed
- Fixed compiler warnings.
- Enabled deterministic builds and SourceLink metadata.

## [1.0.2]

### Changed
- Updated repository metadata, CI/CD release pipelines, and unit test coverage.

## [1.0.1]

### Added
- Initial public NuGet release.
