using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Serialization;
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
            new(false, default, new[] { new ErrorDetail(code, message, field) });

        public static EasyResult<T> Fail(params ErrorDetail[] errors) =>
            new(false, default, errors);

        public static EasyResult<T> Fail(IEnumerable<ErrorDetail> errors) =>
            new(false, default, errors);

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
            if (!Success || Data == null)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = this.Timestamp };

            try
            {
                var newData = mapper(Data);
                return new EasyResult<TNew>(true, newData, null, TraceId, Message) { Timestamp = this.Timestamp };
            }
            catch (Exception ex)
            {
                return EasyResult<TNew>.Fail("MAPPING_ERROR", ex.Message);
            }
        }

        public EasyResult<TNew> Bind<TNew>(Func<T, EasyResult<TNew>> binder)
        {
            if (!Success || Data == null)
                return new EasyResult<TNew>(false, default, Errors, TraceId, Message) { Timestamp = this.Timestamp };

            try
            {
                return binder(Data);
            }
            catch (Exception ex)
            {
                return EasyResult<TNew>.Fail("BINDING_ERROR", ex.Message);
            }
        }

        public void Match(Action<T> onSuccess, Action<IEnumerable<ErrorDetail>> onFailure)
        {
            if (Success && Data != null)
                onSuccess(Data);
            else if (Errors != null)
                onFailure(Errors);
        }

        public TResult Match<TResult>(
            Func<T, TResult> onSuccess,
            Func<IEnumerable<ErrorDetail>, TResult> onFailure)
        {
            return Success && Data != null
                ? onSuccess(Data)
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
            new(false, new[] { new ErrorDetail(code, message, field) });

        public static EasyResult Fail(params ErrorDetail[] errors) =>
            new(false, errors);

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
    /// Pagination metadata.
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
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            return new PageInfo(page, pageSize, totalCount, totalPages);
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
            return new PagedData<T>(items, pageInfo);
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

        public static EasyPagedResult<T> Fail(params ErrorDetail[] errors) =>
            new(false, null, errors);

        public static EasyPagedResult<T> Fail(string code, string message) =>
            new(false, null, new[] { new ErrorDetail(code, message) });
    }

    // ========== MVC Extensions ==========

    public static class EasyResultMvcExtensions
    {
        public static IActionResult ToActionResult<T>(this EasyResult<T> result)
        {
            var statusCode = DetermineStatusCode(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult(this EasyResult result)
        {
            var statusCode = DetermineStatusCode(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        public static IActionResult ToActionResult<T>(this EasyPagedResult<T> result)
        {
            var statusCode = DetermineStatusCode(result.Success, result.Errors);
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

            var statusCode = DetermineStatusCode(result.Success, result.Errors);
            return new ObjectResult(result) { StatusCode = statusCode };
        }

        private static int DetermineStatusCode(bool success, IEnumerable<ErrorDetail>? errors)
        {
            if (success) return StatusCodes.Status200OK;

            if (errors == null || !errors.Any())
                return StatusCodes.Status400BadRequest;

            var errorCodes = errors.Select(e => e.Code.ToUpperInvariant()).ToHashSet();

            if (errorCodes.Contains("NOT_FOUND"))
                return StatusCodes.Status404NotFound;

            if (errorCodes.Contains("UNAUTHORIZED"))
                return StatusCodes.Status401Unauthorized;

            if (errorCodes.Contains("FORBIDDEN"))
                return StatusCodes.Status403Forbidden;

            if (errorCodes.Contains("VALIDATION_ERROR"))
                return StatusCodes.Status422UnprocessableEntity;

            if (errorCodes.Contains("CONFLICT"))
                return StatusCodes.Status409Conflict;

            return StatusCodes.Status400BadRequest;
        }
    }

    // ========== Helper Extensions ==========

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

        public static ErrorDetail ToError(this Exception exception, string code = "EXCEPTION")
        {
            var metadata = new Dictionary<string, object>
            {
                ["ExceptionType"] = exception.GetType().Name,
                ["StackTrace"] = exception.StackTrace ?? string.Empty
            };

            return new ErrorDetail(code, exception.Message, null, metadata);
        }

        public static EasyResult<T> WithTraceId<T>(this EasyResult<T> result, HttpContext context)
        {
            var traceId = context.TraceIdentifier;
            return result with { TraceId = traceId };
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

        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithWarnings<T> Ok(T data, string? message = null) =>
            new(true, data, null, null, null, message);

        public static EasyResultWithWarnings<T> OkWithWarnings(
            T data,
            IEnumerable<Warning> warnings,
            string? message = null) =>
            new(true, data, null, warnings, null, message);

        public static EasyResultWithWarnings<T> Fail(params ErrorDetail[] errors) =>
            new(false, default, errors, null);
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

            var data = results.Select(r => r.Data!);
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
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithMetrics<T> Ok(T data, PerformanceMetrics metrics) =>
            new(true, data, null, metrics);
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
        public static async Task<EasyResultWithMetrics<T>> TrackAsync<T>(
            Func<Task<T>> operation,
            string operationName)
        {
            var sw = Stopwatch.StartNew();
            var startTime = DateTime.UtcNow;

            try
            {
                var data = await operation();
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

        public static EasyResultWithMetrics<T> Track<T>(
            Func<T> operation,
            string operationName)
        {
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

    public record RetryPolicy(
        int MaxAttempts = 3,
        TimeSpan InitialDelay = default,
        double BackoffMultiplier = 2.0,
        Func<Exception, bool>? ShouldRetry = null
    )
    {
        public RetryPolicy() : this(3, TimeSpan.FromMilliseconds(100), 2.0, null) { }
    }

    public static class RetryExecutor
    {
        public static async Task<EasyResult<T>> ExecuteWithRetryAsync<T>(
            Func<Task<EasyResult<T>>> operation,
            RetryPolicy policy,
            Func<Task>? onFailureCompensation = null)
        {
            var attempts = 0;
            var delay = policy.InitialDelay == default
                ? TimeSpan.FromMilliseconds(100)
                : policy.InitialDelay;

            while (attempts < policy.MaxAttempts)
            {
                attempts++;

                try
                {
                    var result = await operation();

                    if (result.Success)
                        return result;

                    if (attempts >= policy.MaxAttempts)
                    {
                        if (onFailureCompensation != null)
                        {
                            try
                            {
                                await onFailureCompensation();
                            }
                            catch (Exception compensationEx)
                            {
                                var errors = result.Errors?.ToList() ?? new List<ErrorDetail>();
                                errors.Add(new ErrorDetail(
                                    "COMPENSATION_FAILED",
                                    $"Compensation failed: {compensationEx.Message}"
                                ));
                                return new EasyResult<T>(false, default, errors);
                            }
                        }

                        return result;
                    }

                    await Task.Delay(delay);
                    delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * policy.BackoffMultiplier);
                }
                catch (Exception ex)
                {
                    if (policy.ShouldRetry != null && !policy.ShouldRetry(ex))
                        return EasyResult<T>.Fail("RETRY_ABORTED", ex.Message);

                    if (attempts >= policy.MaxAttempts)
                        return EasyResult<T>.Fail("MAX_RETRIES_EXCEEDED", ex.Message);

                    await Task.Delay(delay);
                    delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * policy.BackoffMultiplier);
                }
            }

            return EasyResult<T>.Fail("UNEXPECTED_RETRY_EXIT", "Retry loop exited unexpectedly");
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
            if (!_currentResult.Success)
                return this;

            try
            {
                _currentResult = await nextStep(_currentResult.Data!);
            }
            catch (Exception ex)
            {
                _currentResult = EasyResult<T>.Fail("PIPELINE_ERROR", ex.Message);
            }

            return this;
        }

        public ResultPipeline<TNew> Transform<TNew>(Func<T, TNew> transformer)
        {
            if (!_currentResult.Success)
                return new ResultPipeline<TNew>(
                    new EasyResult<TNew>(false, default, _currentResult.Errors));

            try
            {
                var newData = transformer(_currentResult.Data!);
                return new ResultPipeline<TNew>(EasyResult<TNew>.Ok(newData));
            }
            catch (Exception ex)
            {
                return new ResultPipeline<TNew>(
                    EasyResult<TNew>.Fail("TRANSFORM_ERROR", ex.Message));
            }
        }

        public ResultPipeline<T> Tap(Action<T> sideEffect)
        {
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
            if (!_currentResult.Success && _currentResult.Errors != null)
            {
                _currentResult = errorHandler(_currentResult.Errors);
            }

            return this;
        }


        public ResultPipeline<T> Finally(Action<EasyResult<T>> finallyAction)
        {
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
            _rules.Add(rule);
            return this;
        }

        public BusinessRuleValidator<T> AddRule(
            string ruleName,
            Func<T, bool> predicate,
            string errorCode,
            string errorMessage)
        {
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
        public DateTime Timestamp { get; init; } = DateTime.UtcNow;

        public static EasyResultWithContext<T> FromHttpContext(
            EasyResult<T> result,
            HttpContext httpContext)
        {
            var context = new ExecutionContext(
                httpContext.User?.Identity?.Name ?? "Anonymous",
                httpContext.Request.Headers["X-Tenant-Id"].FirstOrDefault() ?? "Default",
                httpContext.TraceIdentifier,
                httpContext.Request.Path,
                httpContext.Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString()),
                DateTime.UtcNow
            );

            return new EasyResultWithContext<T>(
                result.Success,
                result.Data,
                result.Errors,
                context,
                result.TraceId,
                result.Message
            );
        }
    }
}