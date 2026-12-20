using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace SkyWebFramework.Results
{
    // ========== Core Types ==========

    /// <summary>
    /// Represents a structured error with code, message, and optional field reference.
    /// </summary>
    public record ErrorDetail(
        string Code,
        string Message,
        string? Field = null,
        Dictionary<string, object>? Metadata = null
    );

    /// <summary>
    /// Marker interface for all EasyResult types.
    /// </summary>
    public interface IEasyResult
    {
        bool Success { get; }
        IEnumerable<ErrorDetail>? Errors { get; }
        string? TraceId { get; }
        string? Message { get; }
    }

    /// <summary>
    /// Generic result wrapper with success/failure state and optional data.
    /// </summary>
    public record EasyResult<T>(
        bool Success,
        T? Data = default,
        IEnumerable<ErrorDetail>? Errors = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        // Factory methods
        public static EasyResult<T> Ok(T data, string? message = null) =>
            new(true, data, null, null, message);

        public static EasyResult<T> Fail(string code, string message, string? field = null) =>
            new(false, default, new[] { new ErrorDetail(code, message, field) }, null, message);

        public static EasyResult<T> Fail(params ErrorDetail[] errors) =>
            new(false, default, (errors ?? Array.Empty<ErrorDetail>()).ToArray());

        public static EasyResult<T> Fail(IEnumerable<ErrorDetail> errors) =>
            new(false, default, (errors ?? Array.Empty<ErrorDetail>()).ToArray());

        public static EasyResult<T> NotFound(string? message = null) =>
            Fail("NOT_FOUND", message ?? "Resource not found");

        public static EasyResult<T> Unauthorized(string? message = null) =>
            Fail("UNAUTHORIZED", message ?? "Unauthorized access");

        public static EasyResult<T> Forbidden(string? message = null) =>
            Fail("FORBIDDEN", message ?? "Access forbidden");

        public static EasyResult<T> ValidationError(string message, string? field = null) =>
            Fail("VALIDATION_ERROR", message, field);

        public static EasyResult<T> Conflict(string? message = null) =>
            Fail("CONFLICT", message ?? "Resource conflict");

        // Functional methods
        public EasyResult<TNew> Map<TNew>(Func<T, TNew> mapper)
        {
            ArgumentNullException.ThrowIfNull(mapper);

            if (!Success)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = Timestamp };

            try
            {
                var newData = mapper(Data!);
                return new EasyResult<TNew>(true, newData, null, TraceId, Message) { Timestamp = Timestamp };
            }
            catch (Exception ex)
            {
                return new EasyResult<TNew>(false, default, new[] { new ErrorDetail("MAPPING_ERROR", ex.Message) }, TraceId, Message) { Timestamp = Timestamp };
            }
        }

        public async Task<EasyResult<TNew>> MapAsync<TNew>(Func<T, Task<TNew>> mapper)
        {
            ArgumentNullException.ThrowIfNull(mapper);

            if (!Success)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = Timestamp };

            try
            {
                var newData = await mapper(Data!).ConfigureAwait(false);
                return new EasyResult<TNew>(true, newData, null, TraceId, Message) { Timestamp = Timestamp };
            }
            catch (Exception ex)
            {
                return new EasyResult<TNew>(false, default, new[] { new ErrorDetail("MAPPING_ERROR", ex.Message) }, TraceId, Message) { Timestamp = Timestamp };
            }
        }

        public EasyResult<TNew> Bind<TNew>(Func<T, EasyResult<TNew>> binder)
        {
            ArgumentNullException.ThrowIfNull(binder);

            if (!Success)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = Timestamp };

            try
            {
                return binder(Data!);
            }
            catch (Exception ex)
            {
                return new EasyResult<TNew>(false, default, new[] { new ErrorDetail("BINDING_ERROR", ex.Message) }, TraceId, Message) { Timestamp = Timestamp };
            }
        }

        public async Task<EasyResult<TNew>> BindAsync<TNew>(Func<T, Task<EasyResult<TNew>>> binder)
        {
            ArgumentNullException.ThrowIfNull(binder);

            if (!Success)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = Timestamp };

            try
            {
                return await binder(Data!).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return new EasyResult<TNew>(false, default, new[] { new ErrorDetail("BINDING_ERROR", ex.Message) }, TraceId, Message) { Timestamp = Timestamp };
            }
        }

        public void Match(Action<T> onSuccess, Action<IEnumerable<ErrorDetail>> onFailure)
        {
            ArgumentNullException.ThrowIfNull(onSuccess);
            ArgumentNullException.ThrowIfNull(onFailure);

            if (Success)
                onSuccess(Data!);
            else
                onFailure(Errors ?? Array.Empty<ErrorDetail>());
        }

        public TResult Match<TResult>(
            Func<T, TResult> onSuccess,
            Func<IEnumerable<ErrorDetail>, TResult> onFailure)
        {
            ArgumentNullException.ThrowIfNull(onSuccess);
            ArgumentNullException.ThrowIfNull(onFailure);

            return Success
                ? onSuccess(Data!)
                : onFailure(Errors ?? Array.Empty<ErrorDetail>());
        }
    }

    /// <summary>
    /// Result wrapper without generic data (for operations that don't return data).
    /// </summary>
    public record EasyResult(
        bool Success,
        IEnumerable<ErrorDetail>? Errors = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResult Ok(string? message = null) =>
            new(true, null, null, message);

        public static EasyResult Fail(string code, string message, string? field = null) =>
            new(false, new[] { new ErrorDetail(code, message, field) }, null, message);

        public static EasyResult Fail(params ErrorDetail[] errors) =>
            new(false, (errors ?? Array.Empty<ErrorDetail>()).ToArray());

        public static EasyResult Fail(IEnumerable<ErrorDetail> errors) =>
            new(false, (errors ?? Array.Empty<ErrorDetail>()).ToArray());

        public static EasyResult NotFound(string? message = null) =>
            Fail("NOT_FOUND", message ?? "Resource not found");

        public static EasyResult Unauthorized(string? message = null) =>
            Fail("UNAUTHORIZED", message ?? "Unauthorized access");

        public static EasyResult Forbidden(string? message = null) =>
            Fail("FORBIDDEN", message ?? "Access forbidden");

        public static EasyResult ValidationError(string message, string? field = null) =>
            Fail("VALIDATION_ERROR", message, field);

        public static EasyResult Conflict(string? message = null) =>
            Fail("CONFLICT", message ?? "Resource conflict");

        // Convert to generic result
        public EasyResult<T> WithData<T>(T data) =>
            new(Success, data, Errors, TraceId, Message) { Timestamp = this.Timestamp };
    }

    // ========== Pagination ==========

    /// <summary>
    /// Pagination metadata. Page and page size are clamped to at least 1.
    /// </summary>
    public record PageInfo(
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages
    )
    {
        [JsonIgnore]
        public bool HasNextPage => Page < TotalPages;

        [JsonIgnore]
        public bool HasPreviousPage => Page > 1;

        public static PageInfo Create(int page, int pageSize, int totalCount)
        {
            var safePage = Math.Max(1, page);
            var safePageSize = Math.Max(1, pageSize);
            var safeTotal = Math.Max(0, totalCount);
            var totalPages = (int)Math.Ceiling(safeTotal / (double)safePageSize);
            return new PageInfo(safePage, safePageSize, safeTotal, totalPages);
        }
    }

    /// <summary>
    /// Paginated data container.
    /// </summary>
    public record PagedData<T>(
        IEnumerable<T> Items,
        PageInfo PageInfo
    )
    {
        public static PagedData<T> Create(IEnumerable<T> items, int page, int pageSize, int totalCount)
        {
            var pageInfo = PageInfo.Create(page, pageSize, totalCount);
            return new PagedData<T>(items ?? Array.Empty<T>(), pageInfo);
        }
    }

    /// <summary>
    /// Result wrapper for paginated lists.
    /// </summary>
    public record EasyPagedResult<T>(
        bool Success,
        PagedData<T>? Data = null,
        IEnumerable<ErrorDetail>? Errors = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyPagedResult<T> Ok(IEnumerable<T> items, int page, int pageSize, int totalCount) =>
            new(true, PagedData<T>.Create(items, page, pageSize, totalCount));

        public static EasyPagedResult<T> Ok(PagedData<T> data) =>
            new(true, data);

        public static EasyPagedResult<T> Ok(PagedData<T> data, string? message) =>
            new(true, data, null, null, message);

        public static EasyPagedResult<T> Fail(params ErrorDetail[] errors) =>
            new(false, null, (errors ?? Array.Empty<ErrorDetail>()).ToArray());

        public static EasyPagedResult<T> Fail(string code, string message) =>
            new(false, null, new[] { new ErrorDetail(code, message) }, null, message);

        public static EasyPagedResult<T> Fail(string code, string message, string? field) =>
            new(false, null, new[] { new ErrorDetail(code, message, field) }, null, message);

        public static EasyPagedResult<T> NotFound(string? message = null) =>
            Fail("NOT_FOUND", message ?? "Resource not found");

        public static EasyPagedResult<T> Unauthorized(string? message = null) =>
            Fail("UNAUTHORIZED", message ?? "Unauthorized access");

        public static EasyPagedResult<T> Forbidden(string? message = null) =>
            Fail("FORBIDDEN", message ?? "Access forbidden");

        public static EasyPagedResult<T> ValidationError(string message, string? field = null) =>
            Fail("VALIDATION_ERROR", message, field);

        public static EasyPagedResult<T> Conflict(string? message = null) =>
            Fail("CONFLICT", message ?? "Resource conflict");
    }

    // ========== HTTP STATUS CODE MAPPING ==========

    /// <summary>
    /// Maps result error codes to HTTP status codes. You can register custom mappings.
    /// </summary>
    public static class ResultStatusCodes
    {
        private static readonly Dictionary<string, int> Defaults = new(StringComparer.OrdinalIgnoreCase)
        {
            ["NOT_FOUND"] = StatusCodes.Status404NotFound,
            ["UNAUTHORIZED"] = StatusCodes.Status401Unauthorized,
            ["FORBIDDEN"] = StatusCodes.Status403Forbidden,
            ["VALIDATION_ERROR"] = StatusCodes.Status422UnprocessableEntity,
            ["CONFLICT"] = StatusCodes.Status409Conflict,
            ["BAD_REQUEST"] = StatusCodes.Status400BadRequest,
            ["TOO_MANY_REQUESTS"] = StatusCodes.Status429TooManyRequests,
            ["RATE_LIMIT_EXCEEDED"] = StatusCodes.Status429TooManyRequests,
            ["SERVICE_UNAVAILABLE"] = StatusCodes.Status503ServiceUnavailable,
            ["INTERNAL_ERROR"] = StatusCodes.Status500InternalServerError,
            ["SERVER_ERROR"] = StatusCodes.Status500InternalServerError,
            ["EXCEPTION"] = StatusCodes.Status500InternalServerError
        };

        private static readonly string[] PriorityOrder =
        {
            "UNAUTHORIZED", "FORBIDDEN", "NOT_FOUND", "CONFLICT", "VALIDATION_ERROR",
            "TOO_MANY_REQUESTS", "RATE_LIMIT_EXCEEDED", "SERVICE_UNAVAILABLE",
            "INTERNAL_ERROR", "SERVER_ERROR", "EXCEPTION", "BAD_REQUEST"
        };

        private static readonly ConcurrentDictionary<string, int> Custom = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Register a custom error code to status code mapping.
        /// </summary>
        public static void Register(string errorCode, int statusCode)
        {
            if (string.IsNullOrWhiteSpace(errorCode))
                throw new ArgumentException("Error code must not be empty.", nameof(errorCode));
            if (statusCode < 100 || statusCode > 599)
                throw new ArgumentOutOfRangeException(nameof(statusCode), "Status code must be between 100 and 599.");

            Custom[errorCode.Trim()] = statusCode;
        }

        /// <summary>
        /// Remove a custom mapping.
        /// </summary>
        public static bool Unregister(string errorCode) =>
            !string.IsNullOrWhiteSpace(errorCode) && Custom.TryRemove(errorCode.Trim(), out _);

        /// <summary>
        /// Remove all custom mappings and return to the built-in defaults.
        /// </summary>
        public static void ResetToDefaults() => Custom.Clear();

        /// <summary>
        /// Resolve the HTTP status code for a set of errors.
        /// </summary>
        public static int ResolveErrorStatus(IEnumerable<ErrorDetail>? errors)
        {
            var codes = errors?
                .Where(e => e != null && !string.IsNullOrWhiteSpace(e.Code))
                .Select(e => e.Code.Trim().ToUpperInvariant())
                .ToList();

            if (codes == null || codes.Count == 0)
                return StatusCodes.Status400BadRequest;

            foreach (var code in codes)
            {
                if (Custom.TryGetValue(code, out var customStatus))
                    return customStatus;
            }

            foreach (var code in PriorityOrder)
            {
                if (codes.Contains(code))
                    return Defaults[code];
            }

            return StatusCodes.Status400BadRequest;
        }

        /// <summary>
        /// Resolve the HTTP status code for a result.
        /// </summary>
        public static int Resolve(bool success, IEnumerable<ErrorDetail>? errors, int successStatusCode = StatusCodes.Status200OK) =>
            success ? successStatusCode : ResolveErrorStatus(errors);
    }

    // ========== MVC EXTENSIONS ==========

    public static class EasyResultMvcExtensions
    {
        public static IActionResult ToActionResult<T>(this EasyResult<T> result)
        {
            var statusCode = ResultStatusCodes.Resolve(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult(this EasyResult result)
        {
            var statusCode = ResultStatusCodes.Resolve(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult<T>(this EasyPagedResult<T> result)
        {
            var statusCode = ResultStatusCodes.Resolve(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult<T>(
            this EasyResult<T> result,
            int successStatusCode = StatusCodes.Status200OK)
        {
            if (result.Success)
            {
                return new ObjectResult(result) { StatusCode = successStatusCode };
            }

            var statusCode = ResultStatusCodes.Resolve(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult<T>(
            this EasyPagedResult<T> result,
            int successStatusCode)
        {
            if (result.Success)
            {
                return new ObjectResult(result) { StatusCode = successStatusCode };
            }

            var statusCode = ResultStatusCodes.Resolve(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        /// <summary>
        /// Convert a failure result to an RFC 7807 ProblemDetails response.
        /// A success result is returned as the normal JSON payload.
        /// </summary>
        public static IActionResult ToProblemDetails<T>(this EasyResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? new ObjectResult(result) { StatusCode = successStatusCode }
                : BuildProblemResult(result);

        public static IActionResult ToProblemDetails(this EasyResult result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? new ObjectResult(result) { StatusCode = successStatusCode }
                : BuildProblemResult(result);

        public static IActionResult ToProblemDetails<T>(this EasyPagedResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? new ObjectResult(result) { StatusCode = successStatusCode }
                : BuildProblemResult(result);

        private static IActionResult BuildProblemResult(IEasyResult result)
        {
            var problem = BuildProblemDetails(result);
            var objectResult = new ObjectResult(problem) { StatusCode = problem.Status };
            objectResult.ContentTypes.Add("application/problem+json");
            return objectResult;
        }

        internal static ProblemDetails BuildProblemDetails(IEasyResult result)
        {
            var errors = (result.Errors ?? Array.Empty<ErrorDetail>()).ToList();
            var status = ResultStatusCodes.ResolveErrorStatus(errors);
            var detail = result.Message
                ?? (errors.Count > 0 ? errors[0].Message : null)
                ?? "The request failed.";

            var problem = new ProblemDetails
            {
                Status = status,
                Title = Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status),
                Detail = detail,
                Type = "about:blank"
            };

            problem.Extensions["errors"] = errors;
            if (!string.IsNullOrWhiteSpace(result.TraceId))
                problem.Extensions["traceId"] = result.TraceId;

            return problem;
        }
    }

    // ========== MINIMAL API EXTENSIONS (.NET 8+) ==========

    public static class EasyResultHttpExtensions
    {
        /// <summary>
        /// Convert a result to an ASP.NET Core Minimal API <see cref="IResult"/>.
        /// </summary>
        public static IResult ToHttpResult<T>(this EasyResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : Microsoft.AspNetCore.Http.Results.Json(result, statusCode: ResultStatusCodes.ResolveErrorStatus(result.Errors));

        public static IResult ToHttpResult(this EasyResult result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : Microsoft.AspNetCore.Http.Results.Json(result, statusCode: ResultStatusCodes.ResolveErrorStatus(result.Errors));

        public static IResult ToHttpResult<T>(this EasyPagedResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : Microsoft.AspNetCore.Http.Results.Json(result, statusCode: ResultStatusCodes.ResolveErrorStatus(result.Errors));

        /// <summary>
        /// Convert a result to a Minimal API <see cref="IResult"/>.
        /// Failures use an RFC 7807 ProblemDetails payload.
        /// </summary>
        public static IResult ToProblemHttpResult<T>(this EasyResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : BuildProblemHttpResult(result);

        public static IResult ToProblemHttpResult(this EasyResult result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : BuildProblemHttpResult(result);

        public static IResult ToProblemHttpResult<T>(this EasyPagedResult<T> result, int successStatusCode = StatusCodes.Status200OK) =>
            result.Success
                ? Microsoft.AspNetCore.Http.Results.Json(result, statusCode: successStatusCode)
                : BuildProblemHttpResult(result);

        private static IResult BuildProblemHttpResult(IEasyResult result)
        {
            var problem = EasyResultMvcExtensions.BuildProblemDetails(result);
            return Microsoft.AspNetCore.Http.Results.Json(problem, statusCode: problem.Status, contentType: "application/problem+json");
        }
    }

    // ========== HELPER EXTENSIONS ==========

    public static class EasyResultExtensions
    {
        public static EasyResult<T> AsSuccess<T>(this T value, string? message = null) =>
            EasyResult<T>.Ok(value, message);

        public static EasyResult<T> AsFailure<T>(this IEnumerable<ErrorDetail> errors) =>
            EasyResult<T>.Fail(errors);

        public static EasyResult<T> AsFailure<T>(this ErrorDetail error) =>
            EasyResult<T>.Fail(error);

        public static ErrorDetail ToError(
            this string message,
            string code = "ERROR",
            string? field = null,
            Dictionary<string, object>? metadata = null) =>
            new(code, message, field, metadata);

        /// <summary>
        /// Convert an exception to an ErrorDetail.
        /// Stack traces are excluded by default to prevent leaking internal details.
        /// </summary>
        public static ErrorDetail ToError(this Exception exception, string code = "EXCEPTION", bool includeStackTrace = false)
        {
            ArgumentNullException.ThrowIfNull(exception);

            var metadata = new Dictionary<string, object>
            {
                ["ExceptionType"] = exception.GetType().Name
            };

            if (includeStackTrace)
                metadata["StackTrace"] = exception.StackTrace ?? string.Empty;

            return new ErrorDetail(code, exception.Message, null, metadata);
        }

        public static EasyResult<T> WithTraceId<T>(this EasyResult<T> result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyResult WithTraceId(this EasyResult result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyPagedResult<T> WithTraceId<T>(this EasyPagedResult<T> result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyResultWithWarnings<T> WithTraceId<T>(this EasyResultWithWarnings<T> result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyResultWithMetrics<T> WithTraceId<T>(this EasyResultWithMetrics<T> result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyResultWithContext<T> WithTraceId<T>(this EasyResultWithContext<T> result, HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return result with { TraceId = context.TraceIdentifier };
        }

        public static EasyResult<T> EnsureData<T>(this EasyResult<T> result, string? errorMessage = null)
        {
            if (result.Success && result.Data == null)
            {
                return EasyResult<T>.Fail("NO_DATA", errorMessage ?? "Expected data but found none");
            }
            return result;
        }

        public static IEnumerable<ErrorDetail> ToErrorDetails(
            this IEnumerable<System.ComponentModel.DataAnnotations.ValidationResult> validationResults)
        {
            return validationResults.Select(v => new ErrorDetail(
                "VALIDATION_ERROR",
                v.ErrorMessage ?? "Validation failed",
                v.MemberNames.FirstOrDefault()
            ));
        }
    }

    // ========== ENHANCED FEATURES ==========

    // ========== 1. WARNING SYSTEM ==========

    public record Warning(
        string Code,
        string Message,
        string? Field = null,
        WarningSeverity Severity = WarningSeverity.Low
    );

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum WarningSeverity
    {
        Low,
        Medium,
        High
    }

    public record EasyResultWithWarnings<T>(
        bool Success,
        T? Data = default,
        IEnumerable<ErrorDetail>? Errors = null,
        IEnumerable<Warning>? Warnings = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool HasWarnings => Warnings?.Any() == true;

        [JsonIgnore]
        public bool IsClean => Success && !HasWarnings;

        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithWarnings<T> Ok(T data, string? message = null) =>
            new(true, data, null, null, null, message);

        public static EasyResultWithWarnings<T> OkWithWarnings(
            T data,
            IEnumerable<Warning> warnings,
            string? message = null) =>
            new(true, data, null, (warnings ?? Array.Empty<Warning>()).ToArray(), null, message);

        public static EasyResultWithWarnings<T> Fail(params ErrorDetail[] errors) =>
            new(false, default, (errors ?? Array.Empty<ErrorDetail>()).ToArray(), null);

        public static EasyResultWithWarnings<T> Fail(string code, string message, string? field = null) =>
            new(false, default, new[] { new ErrorDetail(code, message, field) }, null, null, message);

        public static EasyResultWithWarnings<T> NotFound(string? message = null) =>
            Fail("NOT_FOUND", message ?? "Resource not found");

        public static EasyResultWithWarnings<T> Unauthorized(string? message = null) =>
            Fail("UNAUTHORIZED", message ?? "Unauthorized access");

        public static EasyResultWithWarnings<T> Forbidden(string? message = null) =>
            Fail("FORBIDDEN", message ?? "Access forbidden");

        public static EasyResultWithWarnings<T> ValidationError(string message, string? field = null) =>
            Fail("VALIDATION_ERROR", message, field);

        public static EasyResultWithWarnings<T> Conflict(string? message = null) =>
            Fail("CONFLICT", message ?? "Resource conflict");
    }

    // ========== 2. RESULT COMPOSITION ==========

    public static class ResultComposer
    {
        public static EasyResult<IEnumerable<T>> All<T>(params EasyResult<T>[] results)
        {
            var failures = results.Where(r => !r.Success).ToList();

            if (failures.Any())
            {
                var allErrors = failures.SelectMany(f => f.Errors ?? Array.Empty<ErrorDetail>());
                return EasyResult<IEnumerable<T>>.Fail(allErrors);
            }

            var data = results.Select(r => r.Data!).ToArray();
            return EasyResult<IEnumerable<T>>.Ok(data);
        }

        public static EasyResult<T> Any<T>(params EasyResult<T>[] results)
        {
            var success = results.FirstOrDefault(r => r.Success);

            if (success != null)
                return success;

            var allErrors = results.SelectMany(r => r.Errors ?? Array.Empty<ErrorDetail>());
            return EasyResult<T>.Fail(allErrors);
        }

        public static CompositeResult<T> Collect<T>(params EasyResult<T>[] results)
        {
            var successes = results.Where(r => r.Success).Select(r => r.Data!).ToList();
            var failures = results.Where(r => !r.Success)
                .SelectMany(r => r.Errors ?? Array.Empty<ErrorDetail>()).ToList();

            return new CompositeResult<T>(successes, failures);
        }

        public static EasyResult<TResult> Merge<T1, T2, TResult>(
            EasyResult<T1> result1,
            EasyResult<T2> result2,
            Func<T1, T2, TResult> merger)
        {
            ArgumentNullException.ThrowIfNull(merger);

            if (!result1.Success)
                return EasyResult<TResult>.Fail(result1.Errors ?? Array.Empty<ErrorDetail>());

            if (!result2.Success)
                return EasyResult<TResult>.Fail(result2.Errors ?? Array.Empty<ErrorDetail>());

            try
            {
                var merged = merger(result1.Data!, result2.Data!);
                return EasyResult<TResult>.Ok(merged);
            }
            catch (Exception ex)
            {
                return EasyResult<TResult>.Fail("MERGE_ERROR", ex.Message);
            }
        }
    }

    public record CompositeResult<T>(
        IReadOnlyList<T> Successes,
        IReadOnlyList<ErrorDetail> Failures
    )
    {
        public bool AllSucceeded => !Failures.Any();
        public bool AnySucceeded => Successes.Any();
        public bool AllFailed => !Successes.Any();
        public int SuccessCount => Successes.Count;
        public int FailureCount => Failures.Count;
    }

    // ========== 3. PERFORMANCE TRACKING ==========

    public record EasyResultWithMetrics<T>(
        bool Success,
        T? Data = default,
        IEnumerable<ErrorDetail>? Errors = null,
        PerformanceMetrics? Metrics = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithMetrics<T> Ok(T data, PerformanceMetrics metrics) =>
            new(true, data, null, metrics);

        public static EasyResultWithMetrics<T> Fail(ErrorDetail error, PerformanceMetrics metrics) =>
            new(false, default, new[] { error }, metrics);

        public static EasyResultWithMetrics<T> Fail(IEnumerable<ErrorDetail> errors, PerformanceMetrics metrics) =>
            new(false, default, (errors ?? Array.Empty<ErrorDetail>()).ToArray(), metrics);
    }

    public record PerformanceMetrics(
        TimeSpan Duration,
        DateTime StartTime,
        DateTime EndTime,
        string OperationName,
        Dictionary<string, object>? CustomMetrics = null
    );

    public static class PerformanceTracker
    {
        public static Task<EasyResultWithMetrics<T>> TrackAsync<T>(
            Func<Task<T>> operation,
            string operationName)
        {
            ArgumentNullException.ThrowIfNull(operation);
            return TrackCoreAsync(_ => operation(), operationName, CancellationToken.None);
        }

        public static Task<EasyResultWithMetrics<T>> TrackAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            string operationName,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);
            return TrackCoreAsync(operation, operationName, cancellationToken);
        }

        private static async Task<EasyResultWithMetrics<T>> TrackCoreAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            string operationName,
            CancellationToken cancellationToken)
        {
            var sw = Stopwatch.StartNew();
            var startTime = DateTime.UtcNow;

            try
            {
                var data = await operation(cancellationToken).ConfigureAwait(false);
                sw.Stop();

                var metrics = new PerformanceMetrics(
                    sw.Elapsed,
                    startTime,
                    DateTime.UtcNow,
                    operationName
                );

                return EasyResultWithMetrics<T>.Ok(data, metrics);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                sw.Stop();

                var metrics = new PerformanceMetrics(
                    sw.Elapsed,
                    startTime,
                    DateTime.UtcNow,
                    operationName
                );

                return EasyResultWithMetrics<T>.Fail(
                    new ErrorDetail("CANCELLED", "Operation was cancelled"),
                    metrics);
            }
            catch (Exception ex)
            {
                sw.Stop();

                var metrics = new PerformanceMetrics(
                    sw.Elapsed,
                    startTime,
                    DateTime.UtcNow,
                    operationName
                );

                return new EasyResultWithMetrics<T>(
                    false,
                    default,
                    new[] { ex.ToError() },
                    metrics
                );
            }
        }

        public static EasyResultWithMetrics<T> Track<T>(
            Func<T> operation,
            string operationName)
        {
            ArgumentNullException.ThrowIfNull(operation);

            var sw = Stopwatch.StartNew();
            var startTime = DateTime.UtcNow;

            try
            {
                var data = operation();
                sw.Stop();

                var metrics = new PerformanceMetrics(
                    sw.Elapsed,
                    startTime,
                    DateTime.UtcNow,
                    operationName
                );

                return EasyResultWithMetrics<T>.Ok(data, metrics);
            }
            catch (Exception ex)
            {
                sw.Stop();

                var metrics = new PerformanceMetrics(
                    sw.Elapsed,
                    startTime,
                    DateTime.UtcNow,
                    operationName
                );

                return new EasyResultWithMetrics<T>(
                    false,
                    default,
                    new[] { ex.ToError() },
                    metrics
                );
            }
        }
    }

    // ========== 4. SMART RETRY WITH COMPENSATION ==========

    /// <summary>
    /// Retry configuration. MaxAttempts is clamped to at least 1.
    /// </summary>
    public record RetryPolicy(
        int MaxAttempts = 3,
        TimeSpan InitialDelay = default,
        double BackoffMultiplier = 2.0,
        Func<Exception, bool>? ShouldRetry = null,
        Func<IEnumerable<ErrorDetail>, bool>? ShouldRetryResult = null,
        TimeSpan MaxDelay = default,
        bool UseJitter = true
    )
    {
        public RetryPolicy() : this(3, TimeSpan.FromMilliseconds(100), 2.0, null) { }
    }

    public static class RetryExecutor
    {
        public static async Task<EasyResult<T>> ExecuteWithRetryAsync<T>(
            Func<Task<EasyResult<T>>> operation,
            RetryPolicy policy,
            Func<Task>? onFailureCompensation = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);
            ArgumentNullException.ThrowIfNull(policy);

            var maxAttempts = Math.Max(1, policy.MaxAttempts);
            var attempts = 0;
            var delay = policy.InitialDelay <= TimeSpan.Zero
                ? TimeSpan.FromMilliseconds(100)
                : policy.InitialDelay;

            while (attempts < maxAttempts)
            {
                if (cancellationToken.IsCancellationRequested)
                    return EasyResult<T>.Fail("CANCELLED", "Operation was cancelled");

                attempts++;

                EasyResult<T>? result = null;
                Exception? thrown = null;

                try
                {
                    result = await operation().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return EasyResult<T>.Fail("CANCELLED", "Operation was cancelled");
                }
                catch (Exception ex)
                {
                    thrown = ex;
                }

                if (thrown == null && result != null)
                {
                    if (result.Success)
                        return result;

                    var shouldRetry = policy.ShouldRetryResult == null
                        || policy.ShouldRetryResult(result.Errors ?? Array.Empty<ErrorDetail>());

                    if (!shouldRetry || attempts >= maxAttempts)
                        return await CompensateAsync(result, onFailureCompensation).ConfigureAwait(false);
                }
                else
                {
                    var ex = thrown!;
                    var shouldRetry = policy.ShouldRetry == null || policy.ShouldRetry(ex);

                    if (!shouldRetry)
                    {
                        return await CompensateAsync(
                            EasyResult<T>.Fail("RETRY_ABORTED", ex.Message),
                            onFailureCompensation).ConfigureAwait(false);
                    }

                    if (attempts >= maxAttempts)
                    {
                        return await CompensateAsync(
                            EasyResult<T>.Fail("MAX_RETRIES_EXCEEDED", ex.Message),
                            onFailureCompensation).ConfigureAwait(false);
                    }
                }

                try
                {
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return EasyResult<T>.Fail("CANCELLED", "Operation was cancelled");
                }

                delay = NextDelay(delay, policy);
            }

            return EasyResult<T>.Fail("UNEXPECTED_RETRY_EXIT", "Retry loop exited unexpectedly");
        }

        private static TimeSpan NextDelay(TimeSpan current, RetryPolicy policy)
        {
            var multiplier = policy.BackoffMultiplier > 0 ? policy.BackoffMultiplier : 1.0;
            var ms = current.TotalMilliseconds * multiplier;

            if (policy.MaxDelay > TimeSpan.Zero && ms > policy.MaxDelay.TotalMilliseconds)
                ms = policy.MaxDelay.TotalMilliseconds;

            if (policy.UseJitter)
                ms *= 0.8 + Random.Shared.NextDouble() * 0.4;

            return TimeSpan.FromMilliseconds(Math.Max(0, ms));
        }

        private static async Task<EasyResult<T>> CompensateAsync<T>(
            EasyResult<T> failure,
            Func<Task>? onFailureCompensation)
        {
            if (onFailureCompensation == null)
                return failure;

            try
            {
                await onFailureCompensation().ConfigureAwait(false);
                return failure;
            }
            catch (Exception compensationEx)
            {
                var errors = failure.Errors?.ToList() ?? new List<ErrorDetail>();
                errors.Add(new ErrorDetail(
                    "COMPENSATION_FAILED",
                    $"Compensation failed: {compensationEx.Message}",
                    null,
                    new Dictionary<string, object> { ["ExceptionType"] = compensationEx.GetType().Name }
                ));
                return new EasyResult<T>(false, default, errors, failure.TraceId, failure.Message)
                {
                    Timestamp = failure.Timestamp
                };
            }
        }
    }

    // ========== 5. CONDITIONAL EXECUTION PIPELINE ==========

    public class ResultPipeline<T>
    {
        private EasyResult<T> _currentResult;

        private ResultPipeline(EasyResult<T> initialResult)
        {
            _currentResult = initialResult;
        }

        public static ResultPipeline<T> Start(T initialData) =>
            new(EasyResult<T>.Ok(initialData));

        public static ResultPipeline<T> Start(EasyResult<T> initialResult) =>
            new(initialResult);

        public ResultPipeline<T> Then(Func<T, EasyResult<T>> nextStep)
        {
            ArgumentNullException.ThrowIfNull(nextStep);

            if (!_currentResult.Success)
                return this;

            try
            {
                _currentResult = nextStep(_currentResult.Data!);
            }
            catch (Exception ex)
            {
                _currentResult = EasyResult<T>.Fail("PIPELINE_ERROR", ex.Message);
            }

            return this;
        }

        public async Task<ResultPipeline<T>> ThenAsync(Func<T, Task<EasyResult<T>>> nextStep)
        {
            ArgumentNullException.ThrowIfNull(nextStep);

            if (!_currentResult.Success)
                return this;

            try
            {
                _currentResult = await nextStep(_currentResult.Data!).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _currentResult = EasyResult<T>.Fail("PIPELINE_ERROR", ex.Message);
            }

            return this;
        }

        public ResultPipeline<TNew> Transform<TNew>(Func<T, TNew> transformer)
        {
            ArgumentNullException.ThrowIfNull(transformer);

            if (!_currentResult.Success)
                return new ResultPipeline<TNew>(
                    new EasyResult<TNew>(false, default, _currentResult.Errors, _currentResult.TraceId, _currentResult.Message)
                    {
                        Timestamp = _currentResult.Timestamp
                    });

            try
            {
                var newData = transformer(_currentResult.Data!);
                return new ResultPipeline<TNew>(
                    new EasyResult<TNew>(true, newData, null, _currentResult.TraceId, _currentResult.Message)
                    {
                        Timestamp = _currentResult.Timestamp
                    });
            }
            catch (Exception ex)
            {
                return new ResultPipeline<TNew>(
                    new EasyResult<TNew>(false, default, new[] { new ErrorDetail("TRANSFORM_ERROR", ex.Message) }, _currentResult.TraceId, _currentResult.Message)
                    {
                        Timestamp = _currentResult.Timestamp
                    });
            }
        }

        public ResultPipeline<T> Tap(Action<T> sideEffect)
        {
            ArgumentNullException.ThrowIfNull(sideEffect);

            if (_currentResult.Success && _currentResult.Data != null)
            {
                try
                {
                    sideEffect(_currentResult.Data);
                }
                catch (Exception ex)
                {
                    _currentResult = EasyResult<T>.Fail("SIDE_EFFECT_ERROR", ex.Message);
                }
            }

            return this;
        }

        public ResultPipeline<T> OnError(Func<IEnumerable<ErrorDetail>, EasyResult<T>> errorHandler)
        {
            ArgumentNullException.ThrowIfNull(errorHandler);

            if (!_currentResult.Success && _currentResult.Errors != null)
            {
                try
                {
                    _currentResult = errorHandler(_currentResult.Errors);
                }
                catch (Exception ex)
                {
                    _currentResult = EasyResult<T>.Fail("ERROR_HANDLER_ERROR", ex.Message);
                }
            }

            return this;
        }

        public ResultPipeline<T> Finally(Action<EasyResult<T>> finallyAction)
        {
            ArgumentNullException.ThrowIfNull(finallyAction);

            try
            {
                finallyAction(_currentResult);
            }
            catch
            {
                // Suppress exceptions in finally
            }

            return this;
        }

        public EasyResult<T> Build() => _currentResult;
    }

    // ========== 6. BUSINESS RULE VALIDATION ==========

    public interface IBusinessRule<T>
    {
        string RuleName { get; }
        bool IsSatisfied(T data);
        ErrorDetail GetError();
    }

    public class BusinessRuleValidator<T>
    {
        private readonly List<IBusinessRule<T>> _rules = new();

        public BusinessRuleValidator<T> AddRule(IBusinessRule<T> rule)
        {
            ArgumentNullException.ThrowIfNull(rule);
            _rules.Add(rule);
            return this;
        }

        public BusinessRuleValidator<T> AddRule(
            string ruleName,
            Func<T, bool> predicate,
            string errorCode,
            string errorMessage)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            _rules.Add(new LambdaBusinessRule<T>(ruleName, predicate, errorCode, errorMessage));
            return this;
        }

        public EasyResult<T> Validate(T data)
        {
            var violations = new List<ErrorDetail>();

            foreach (var rule in _rules)
            {
                if (!rule.IsSatisfied(data))
                {
                    violations.Add(rule.GetError());
                }
            }

            return violations.Any()
                ? EasyResult<T>.Fail(violations)
                : EasyResult<T>.Ok(data);
        }

        private class LambdaBusinessRule<TData> : IBusinessRule<TData>
        {
            private readonly Func<TData, bool> _predicate;
            private readonly string _errorCode;
            private readonly string _errorMessage;

            public string RuleName { get; }

            public LambdaBusinessRule(
                string ruleName,
                Func<TData, bool> predicate,
                string errorCode,
                string errorMessage)
            {
                RuleName = ruleName;
                _predicate = predicate;
                _errorCode = errorCode;
                _errorMessage = errorMessage;
            }

            public bool IsSatisfied(TData data) => _predicate(data);

            public ErrorDetail GetError() => new(_errorCode, _errorMessage, null,
                new Dictionary<string, object> { ["RuleName"] = RuleName });
        }
    }

    // ========== 7. CONTEXTUAL METADATA ==========

    public record ExecutionContext(
        string UserId,
        string TenantId,
        string CorrelationId,
        string RequestPath,
        Dictionary<string, string> Headers,
        DateTime RequestTime
    );

    public record EasyResultWithContext<T>(
        bool Success,
        T? Data = default,
        IEnumerable<ErrorDetail>? Errors = null,
        ExecutionContext? Context = null,
        string? TraceId = null,
        string? Message = null
    ) : IEasyResult
    {
        [JsonIgnore]
        public bool IsSuccess => Success;

        [JsonIgnore]
        public bool IsFailure => !Success;

        /// <summary>
        /// Headers that are replaced with "[REDACTED]" when capturing context.
        /// </summary>
        public static readonly IReadOnlySet<string> DefaultSensitiveHeaders =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Authorization",
                "Proxy-Authorization",
                "Cookie",
                "Set-Cookie",
                "X-API-Key",
                "X-Auth-Token"
            };

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithContext<T> FromHttpContext(
            EasyResult<T> result,
            HttpContext httpContext,
            IEnumerable<string>? sensitiveHeaders = null)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(httpContext);

            var sensitive = sensitiveHeaders == null
                ? DefaultSensitiveHeaders
                : new HashSet<string>(sensitiveHeaders, StringComparer.OrdinalIgnoreCase);

            var headers = httpContext.Request.Headers.ToDictionary(
                h => h.Key,
                h => sensitive.Contains(h.Key) ? "[REDACTED]" : h.Value.ToString());

            var context = new ExecutionContext(
                httpContext.User?.Identity?.Name ?? "Anonymous",
                httpContext.Request.Headers["X-Tenant-Id"].FirstOrDefault() ?? "Default",
                httpContext.TraceIdentifier,
                httpContext.Request.Path,
                headers,
                DateTime.UtcNow
            );

            return new EasyResultWithContext<T>(
                result.Success,
                result.Data,
                result.Errors,
                context,
                result.TraceId,
                result.Message
            )
            {
                Timestamp = result.Timestamp
            };
        }
    }
}
