using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SkyWebFramework.Results;

namespace SkyWebFramework.Results.Tests;

public class ResultsTests
{
    // ===== Core =====

    [Fact]
    public void Ok_CreatesSuccessResultWithData()
    {
        var result = EasyResult<string>.Ok("hello", "Done");

        Assert.True(result.Success);
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal("hello", result.Data);
        Assert.Equal("Done", result.Message);
        Assert.Null(result.Errors);
    }

    [Fact]
    public void Fail_AndNotFound_CreateFailureResults()
    {
        var notFound = EasyResult<int>.NotFound("Item missing");
        var validation = EasyResult<int>.ValidationError("Invalid email", "Email");
        var conflict = EasyResult<int>.Conflict();
        var unauthorized = EasyResult<int>.Unauthorized();
        var forbidden = EasyResult<int>.Forbidden();

        Assert.False(notFound.Success);
        Assert.Equal("NOT_FOUND", notFound.Errors!.First().Code);
        Assert.Equal("VALIDATION_ERROR", validation.Errors!.First().Code);
        Assert.Equal("Email", validation.Errors!.First().Field);
        Assert.Equal("CONFLICT", conflict.Errors!.First().Code);
        Assert.Equal("UNAUTHORIZED", unauthorized.Errors!.First().Code);
        Assert.Equal("FORBIDDEN", forbidden.Errors!.First().Code);
    }

    [Fact]
    public void Fail_MaterializesErrors()
    {
        var errors = new List<ErrorDetail> { new("A", "one") };
        var result = EasyResult<int>.Fail(errors);
        errors.Add(new ErrorDetail("B", "two"));

        Assert.Single(result.Errors!);
    }

    [Fact]
    public void Map_AndBind_TransformSuccessResult()
    {
        var result = EasyResult<int>.Ok(10)
            .Map(x => x * 2)
            .Bind(x => EasyResult<string>.Ok($"Value:{x}"));

        Assert.True(result.Success);
        Assert.Equal("Value:20", result.Data);
    }

    [Fact]
    public void Match_InvokesCorrectBranch()
    {
        var okOutput = EasyResult<int>.Ok(42).Match(
            onSuccess: v => $"ok:{v}",
            onFailure: _ => "fail");

        var failOutput = EasyResult<int>.Fail("ERR", "boom").Match(
            onSuccess: v => $"ok:{v}",
            onFailure: errs => errs.First().Code);

        Assert.Equal("ok:42", okOutput);
        Assert.Equal("ERR", failOutput);
    }

    [Fact]
    public void SuccessWithNullData_UsesSuccessPath()
    {
        var result = EasyResult<string?>.Ok(null, "empty ok");

        var mapped = result.Map(x => x ?? "was-null");
        var matched = result.Match(_ => "success", _ => "failure");
        var actionCalled = false;
        result.Match(_ => actionCalled = true, _ => { });

        Assert.True(mapped.Success);
        Assert.Equal("was-null", mapped.Data);
        Assert.Equal("success", matched);
        Assert.True(actionCalled);
    }

    [Fact]
    public void Match_OnFailureWithoutErrors_CallsFailureBranch()
    {
        var result = new EasyResult<int>(false);
        var called = false;

        result.Match(_ => { }, _ => called = true);

        Assert.True(called);
    }

    [Fact]
    public void Map_Failure_PreservesTraceIdAndErrors()
    {
        var result = EasyResult<int>.Fail("ERR", "boom") with { TraceId = "trace-1" };
        var mapped = result.Map(x => x.ToString());

        Assert.False(mapped.Success);
        Assert.Equal("trace-1", mapped.TraceId);
        Assert.Equal("ERR", mapped.Errors!.First().Code);
    }

    [Fact]
    public void Map_WhenMapperThrows_ReturnsFailureWithTraceId()
    {
        var result = EasyResult<int>.Ok(1) with { TraceId = "trace-2" };
        var mapped = result.Map<string>(_ => throw new InvalidOperationException("bad map"));

        Assert.False(mapped.Success);
        Assert.Equal("MAPPING_ERROR", mapped.Errors!.First().Code);
        Assert.Equal("trace-2", mapped.TraceId);
    }

    [Fact]
    public async Task MapAsync_AndBindAsync_Work()
    {
        var mapped = await EasyResult<int>.Ok(5).MapAsync(async x =>
        {
            await Task.Yield();
            return x * 3;
        });
        var bound = await mapped.BindAsync(async x =>
        {
            await Task.Yield();
            return EasyResult<string>.Ok($"n={x}");
        });

        Assert.True(bound.Success);
        Assert.Equal("n=15", bound.Data);
    }

    [Fact]
    public async Task MapAsync_WhenFailure_DoesNotCallMapper()
    {
        var called = false;
        var result = await EasyResult<int>.Fail("E", "fail").MapAsync<int>(async _ =>
        {
            called = true;
            await Task.Yield();
            return 1;
        });

        Assert.False(result.Success);
        Assert.False(called);
        Assert.Equal("E", result.Errors!.First().Code);
    }

    [Fact]
    public void NonGenericResult_WithData_AndOk()
    {
        var ok = EasyResult.Ok("done");
        var withData = EasyResult.NotFound("missing").WithData(123);

        Assert.True(ok.Success);
        Assert.Equal("done", ok.Message);
        Assert.False(withData.Success);
        Assert.Equal(123, withData.Data);
        Assert.Equal("missing", withData.Message);
    }

    // ===== Extensions and errors =====

    [Fact]
    public void ToError_HidesStackTraceByDefault()
    {
        Exception caught;
        try { throw new InvalidOperationException("kaboom"); }
        catch (Exception ex) { caught = ex; }

        var safe = caught.ToError();
        var withStack = caught.ToError(includeStackTrace: true);

        Assert.Equal("EXCEPTION", safe.Code);
        Assert.False(safe.Metadata!.ContainsKey("StackTrace"));
        Assert.Equal("InvalidOperationException", safe.Metadata["ExceptionType"]);
        Assert.True(withStack.Metadata!.ContainsKey("StackTrace"));
    }

    [Fact]
    public void EnsureData_ReturnsFailureWhenDataMissing()
    {
        var okNull = EasyResult<string?>.Ok(null);
        var checkedResult = okNull.EnsureData("need data");

        Assert.False(checkedResult.Success);
        Assert.Equal("NO_DATA", checkedResult.Errors!.First().Code);
        Assert.True(EasyResult<string>.Ok("x").EnsureData().Success);
    }

    [Fact]
    public void WithTraceId_WorksForAllResultTypes()
    {
        var context = new DefaultHttpContext { TraceIdentifier = "trace-ctx" };

        Assert.Equal("trace-ctx", EasyResult.Ok().WithTraceId(context).TraceId);
        Assert.Equal("trace-ctx", EasyResult<int>.Ok(1).WithTraceId(context).TraceId);
        Assert.Equal("trace-ctx", EasyPagedResult<int>.Ok(Array.Empty<int>(), 1, 10, 0).WithTraceId(context).TraceId);
        Assert.Equal("trace-ctx", EasyResultWithWarnings<int>.Ok(1).WithTraceId(context).TraceId);
        Assert.Equal("trace-ctx", EasyResultWithMetrics<int>.Ok(1, Metrics("op")).WithTraceId(context).TraceId);
    }

    [Fact]
    public void ValidationResults_ConvertToErrorDetails()
    {
        var validation = new List<ValidationResult>
        {
            new("Email is required", new[] { "Email" }),
            new("Name is required")
        };

        var details = validation.ToErrorDetails().ToList();

        Assert.Equal(2, details.Count);
        Assert.Equal("Email", details[0].Field);
        Assert.Null(details[1].Field);
        Assert.All(details, d => Assert.Equal("VALIDATION_ERROR", d.Code));
    }

    // ===== Pagination =====

    [Fact]
    public void PageInfo_ClampsInvalidValues()
    {
        var info = PageInfo.Create(page: 0, pageSize: 0, totalCount: -5);
        Assert.Equal(1, info.Page);
        Assert.Equal(1, info.PageSize);
        Assert.Equal(0, info.TotalCount);
        Assert.Equal(0, info.TotalPages);

        var normal = PageInfo.Create(2, 10, 50);
        Assert.Equal(5, normal.TotalPages);
        Assert.True(normal.HasNextPage);
        Assert.True(normal.HasPreviousPage);
    }

    [Fact]
    public void EasyPagedResult_Factories_Work()
    {
        var ok = EasyPagedResult<string>.Ok(new[] { "a", "b" }, 1, 2, 4);
        var okWithMessage = EasyPagedResult<string>.Ok(ok.Data!, "loaded");
        var notFound = EasyPagedResult<string>.NotFound("none");
        var validation = EasyPagedResult<string>.ValidationError("bad", "page");
        var conflict = EasyPagedResult<string>.Conflict();
        var forbidden = EasyPagedResult<string>.Forbidden();
        var unauthorized = EasyPagedResult<string>.Unauthorized();

        Assert.True(ok.Success);
        Assert.Equal(2, ok.Data!.PageInfo.TotalPages);
        Assert.Equal("loaded", okWithMessage.Message);
        Assert.Equal("NOT_FOUND", notFound.Errors!.First().Code);
        Assert.Equal("page", validation.Errors!.First().Field);
        Assert.Equal("CONFLICT", conflict.Errors!.First().Code);
        Assert.Equal("FORBIDDEN", forbidden.Errors!.First().Code);
        Assert.Equal("UNAUTHORIZED", unauthorized.Errors!.First().Code);
    }

    // ===== HTTP status mapping, MVC, ProblemDetails, Minimal API =====

    [Theory]
    [InlineData("NOT_FOUND", 404)]
    [InlineData("UNAUTHORIZED", 401)]
    [InlineData("FORBIDDEN", 403)]
    [InlineData("VALIDATION_ERROR", 422)]
    [InlineData("CONFLICT", 409)]
    [InlineData("BAD_REQUEST", 400)]
    [InlineData("TOO_MANY_REQUESTS", 429)]
    [InlineData("SERVICE_UNAVAILABLE", 503)]
    [InlineData("INTERNAL_ERROR", 500)]
    [InlineData("SOMETHING_ELSE", 400)]
    public void DefaultStatusMapping_ReturnsExpectedCode(string code, int expected)
    {
        var result = EasyResult<int>.Fail(code, "message");
        var action = (ObjectResult)result.ToActionResult();

        Assert.Equal(expected, action.StatusCode);
    }

    [Fact]
    public void CustomStatusMapping_OverridesAndResets()
    {
        try
        {
            ResultStatusCodes.Register("TEAPOT", 418);
            var result = EasyResult<int>.Fail("TEAPOT", "short and stout");

            Assert.Equal(418, ((ObjectResult)result.ToActionResult()).StatusCode);
            Assert.True(ResultStatusCodes.Unregister("TEAPOT"));
            Assert.Equal(400, ((ObjectResult)result.ToActionResult()).StatusCode);
        }
        finally
        {
            ResultStatusCodes.ResetToDefaults();
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => ResultStatusCodes.Register("X", 999));
        Assert.Throws<ArgumentException>(() => ResultStatusCodes.Register(" ", 400));
    }

    [Fact]
    public void ToActionResult_SupportsCustomSuccessCode()
    {
        var ok = (ObjectResult)EasyResult<int>.Ok(1).ToActionResult(StatusCodes.Status201Created);
        var paged = (ObjectResult)EasyPagedResult<int>.Ok(new[] { 1 }, 1, 10, 1).ToActionResult(StatusCodes.Status206PartialContent);

        Assert.Equal(201, ok.StatusCode);
        Assert.Equal(206, paged.StatusCode);
        Assert.Equal(200, ((ObjectResult)EasyResult.Ok().ToActionResult()).StatusCode);
    }

    [Fact]
    public void ToProblemDetails_ReturnsProblemPayloadOnFailure()
    {
        var failure = EasyResult<int>.Fail("VALIDATION_ERROR", "Bad input", "Name") with { TraceId = "t-9" };

        var result = failure.ToProblemDetails();

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(422, objectResult.StatusCode);
        Assert.Contains("application/problem+json", objectResult.ContentTypes);
        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(422, problem.Status);
        Assert.Equal("Unprocessable Entity", problem.Title);
        Assert.Equal("Bad input", problem.Detail);
        Assert.Equal("t-9", problem.Extensions["traceId"]);
        var errors = Assert.IsAssignableFrom<IEnumerable<ErrorDetail>>(problem.Extensions["errors"]);
        Assert.Single(errors);
    }

    [Fact]
    public void ToProblemDetails_ReturnsNormalPayloadOnSuccess()
    {
        var ok = EasyResult<int>.Ok(5, "fine");
        var objectResult = Assert.IsType<ObjectResult>(ok.ToProblemDetails(201));

        Assert.Equal(201, objectResult.StatusCode);
        Assert.Same(ok, objectResult.Value);
    }

    [Fact]
    public void ToHttpResult_MapsSuccessAndFailureStatuses()
    {
        var ok = EasyResult<int>.Ok(5).ToHttpResult();
        var created = EasyResult<int>.Ok(5).ToHttpResult(201);
        var notFound = EasyResult<int>.NotFound().ToHttpResult();
        var paged = EasyPagedResult<int>.NotFound().ToHttpResult();
        var nonGeneric = EasyResult.Unauthorized().ToHttpResult();

        Assert.Equal(200, ((IStatusCodeHttpResult)ok).StatusCode);
        Assert.Equal(201, ((IStatusCodeHttpResult)created).StatusCode);
        Assert.Equal(404, ((IStatusCodeHttpResult)notFound).StatusCode);
        Assert.Equal(404, ((IStatusCodeHttpResult)paged).StatusCode);
        Assert.Equal(401, ((IStatusCodeHttpResult)nonGeneric).StatusCode);
    }

    [Fact]
    public void ToProblemHttpResult_MapsStatusAndContentType()
    {
        var failure = EasyResult<int>.Conflict("duplicate").ToProblemHttpResult();
        var ok = EasyResult<int>.Ok(1).ToProblemHttpResult();

        Assert.Equal(409, ((IStatusCodeHttpResult)failure).StatusCode);
        Assert.Equal(200, ((IStatusCodeHttpResult)ok).StatusCode);
        var problem = Assert.IsType<ProblemDetails>(((IValueHttpResult)failure).Value);
        Assert.Equal(409, problem.Status);
        Assert.Equal("duplicate", problem.Detail);
    }

    // ===== Warnings =====

    [Fact]
    public void Warnings_SerializeSeverityAsString()
    {
        var warning = new Warning("LOW", "Low value", "Amount", WarningSeverity.Medium);
        var json = JsonSerializer.Serialize(warning);

        Assert.Contains("\"Medium\"", json);
        Assert.DoesNotContain("\"Severity\":1", json);
    }

    [Fact]
    public void EasyResultWithWarnings_FactoriesAndFlags()
    {
        var clean = EasyResultWithWarnings<int>.Ok(1);
        var warned = EasyResultWithWarnings<int>.OkWithWarnings(1, new[] { new Warning("W", "warn") }, "ok");
        var failed = EasyResultWithWarnings<int>.ValidationError("bad", "Field");
        var notFound = EasyResultWithWarnings<int>.NotFound();

        Assert.True(clean.IsClean);
        Assert.False(warned.IsClean);
        Assert.True(warned.HasWarnings);
        Assert.Equal("ok", warned.Message);
        Assert.False(failed.Success);
        Assert.Equal("VALIDATION_ERROR", failed.Errors!.First().Code);
        Assert.Equal("Field", failed.Errors!.First().Field);
        Assert.Equal("NOT_FOUND", notFound.Errors!.First().Code);
    }

    // ===== Composition =====

    [Fact]
    public void ResultComposer_AllAnyCollectMerge()
    {
        var ok1 = EasyResult<int>.Ok(1);
        var ok2 = EasyResult<int>.Ok(2);
        var fail = EasyResult<int>.Fail("E", "bad");

        var all = ResultComposer.All(ok1, ok2);
        var allFail = ResultComposer.All(ok1, fail);
        var any = ResultComposer.Any(fail, ok2);
        var anyFail = ResultComposer.Any(fail);
        var composite = ResultComposer.Collect(ok1, fail, ok2);
        var merged = ResultComposer.Merge(ok1, ok2, (a, b) => a + b);

        Assert.True(all.Success);
        Assert.Equal(new[] { 1, 2 }, all.Data!.ToArray());
        Assert.False(allFail.Success);
        Assert.Equal("E", allFail.Errors!.First().Code);
        Assert.Equal(2, any.Data);
        Assert.False(anyFail.Success);
        Assert.True(composite.AllSucceeded == false);
        Assert.True(composite.AnySucceeded);
        Assert.False(composite.AllFailed);
        Assert.Equal(2, composite.SuccessCount);
        Assert.Equal(1, composite.FailureCount);
        Assert.Equal(3, merged.Data);
    }

    // ===== Performance tracking =====

    private static PerformanceMetrics Metrics(string name) =>
        new(TimeSpan.FromMilliseconds(1), DateTime.UtcNow, DateTime.UtcNow, name);

    [Fact]
    public async Task PerformanceTracker_TracksSuccessAndFailure()
    {
        var ok = await PerformanceTracker.TrackAsync(async () =>
        {
            await Task.Yield();
            return 7;
        }, "Load");
        var failed = await PerformanceTracker.TrackAsync<int>(async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("nope");
        }, "LoadFail");
        var syncFail = PerformanceTracker.Track<int>(() => throw new InvalidOperationException("sync"), "SyncFail");

        Assert.True(ok.Success);
        Assert.Equal(7, ok.Data);
        Assert.Equal("Load", ok.Metrics!.OperationName);
        Assert.True(ok.Metrics.Duration >= TimeSpan.Zero);
        Assert.False(failed.Success);
        Assert.Equal("nope", failed.Errors!.First().Message);
        Assert.NotNull(failed.Metrics);
        Assert.False(syncFail.Success);
    }

    [Fact]
    public async Task PerformanceTracker_HonorsCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await PerformanceTracker.TrackAsync(
            async token =>
            {
                await Task.Delay(10, token);
                return 1;
            },
            "CancelledOp",
            cts.Token);

        Assert.False(result.Success);
        Assert.Equal("CANCELLED", result.Errors!.First().Code);
        Assert.NotNull(result.Metrics);
    }

    [Fact]
    public void EasyResultWithMetrics_Factories()
    {
        var metrics = Metrics("Op");
        var ok = EasyResultWithMetrics<int>.Ok(1, metrics);
        var fail = EasyResultWithMetrics<int>.Fail(new ErrorDetail("E", "bad"), metrics);

        Assert.True(ok.IsSuccess);
        Assert.False(fail.IsFailure == false);
        Assert.Equal("E", fail.Errors!.First().Code);
    }

    // ===== Retry =====

    [Fact]
    public async Task Retry_StopsImmediatelyWhenShouldRetryResultRejects()
    {
        var attempts = 0;
        var compensations = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () =>
            {
                attempts++;
                return Task.FromResult(EasyResult<int>.Fail("VALIDATION_ERROR", "bad input"));
            },
            new RetryPolicy(MaxAttempts: 5, InitialDelay: TimeSpan.FromMilliseconds(1), ShouldRetryResult: _ => false, UseJitter: false),
            () =>
            {
                compensations++;
                return Task.CompletedTask;
            });

        Assert.False(result.Success);
        Assert.Equal("VALIDATION_ERROR", result.Errors!.First().Code);
        Assert.Equal(1, attempts);
        Assert.Equal(1, compensations);
    }

    [Fact]
    public async Task Retry_SucceedsAfterTransientFailure()
    {
        var attempts = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () =>
            {
                attempts++;
                return Task.FromResult(attempts < 3
                    ? EasyResult<int>.Fail("TEMP", "try again")
                    : EasyResult<int>.Ok(9));
            },
            new RetryPolicy(MaxAttempts: 3, InitialDelay: TimeSpan.FromMilliseconds(1), UseJitter: false));

        Assert.True(result.Success);
        Assert.Equal(9, result.Data);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Retry_CompensatesWhenExceptionsExhaustRetries()
    {
        var attempts = 0;
        var compensations = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync<int>(
            () =>
            {
                attempts++;
                throw new InvalidOperationException("boom");
            },
            new RetryPolicy(MaxAttempts: 2, InitialDelay: TimeSpan.FromMilliseconds(1), ShouldRetry: _ => true, UseJitter: false),
            () =>
            {
                compensations++;
                return Task.CompletedTask;
            });

        Assert.False(result.Success);
        Assert.Equal("MAX_RETRIES_EXCEEDED", result.Errors!.First().Code);
        Assert.Equal(2, attempts);
        Assert.Equal(1, compensations);
    }

    [Fact]
    public async Task Retry_AbortsWhenShouldRetryRejectsException()
    {
        var attempts = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync<int>(
            () =>
            {
                attempts++;
                throw new InvalidOperationException("permanent");
            },
            new RetryPolicy(MaxAttempts: 4, InitialDelay: TimeSpan.FromMilliseconds(1), ShouldRetry: _ => false, UseJitter: false));

        Assert.False(result.Success);
        Assert.Equal("RETRY_ABORTED", result.Errors!.First().Code);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Retry_ReportsCompensationFailure()
    {
        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () => Task.FromResult(EasyResult<int>.Fail("ERR", "original")),
            new RetryPolicy(MaxAttempts: 1, InitialDelay: TimeSpan.FromMilliseconds(1), UseJitter: false),
            () => throw new InvalidOperationException("rollback failed"));

        Assert.False(result.Success);
        Assert.Equal(2, result.Errors!.Count());
        Assert.Equal("ERR", result.Errors!.First().Code);
        Assert.Equal("COMPENSATION_FAILED", result.Errors!.Last().Code);
    }

    [Fact]
    public async Task Retry_PreCancelledToken_ReturnsCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var attempts = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () =>
            {
                attempts++;
                return Task.FromResult(EasyResult<int>.Ok(1));
            },
            new RetryPolicy(MaxAttempts: 3, InitialDelay: TimeSpan.FromMilliseconds(1)),
            cancellationToken: cts.Token);

        Assert.False(result.Success);
        Assert.Equal("CANCELLED", result.Errors!.First().Code);
        Assert.Equal(0, attempts);
    }

    [Fact]
    public async Task Retry_CancelledDuringDelay_ReturnsCancelled()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () => Task.FromResult(EasyResult<int>.Fail("TEMP", "retry")),
            new RetryPolicy(MaxAttempts: 5, InitialDelay: TimeSpan.FromSeconds(5)),
            cancellationToken: cts.Token);

        Assert.False(result.Success);
        Assert.Equal("CANCELLED", result.Errors!.First().Code);
    }

    [Fact]
    public async Task Retry_ClampsMaxAttemptsToAtLeastOne()
    {
        var attempts = 0;

        var result = await RetryExecutor.ExecuteWithRetryAsync(
            () =>
            {
                attempts++;
                return Task.FromResult(EasyResult<int>.Ok(5));
            },
            new RetryPolicy(MaxAttempts: 0, InitialDelay: TimeSpan.FromMilliseconds(1)));

        Assert.True(result.Success);
        Assert.Equal(1, attempts);
    }

    // ===== Pipeline =====

    [Fact]
    public async Task Pipeline_SyncAndAsyncSteps_Work()
    {
        var pipeline = ResultPipeline<int>.Start(1)
            .Then(x => EasyResult<int>.Ok(x + 1))
            .Tap(x => { });

        await pipeline.ThenAsync(async x =>
        {
            await Task.Yield();
            return EasyResult<int>.Ok(x * 10);
        });

        pipeline.Then(x => EasyResult<int>.Ok(x + 5));

        var result = pipeline.Build();

        Assert.True(result.Success);
        Assert.Equal(25, result.Data);
    }

    [Fact]
    public void Pipeline_Transform_PreservesTraceIdAndMessage()
    {
        var start = EasyResult<int>.Ok(2) with { TraceId = "trace-p", Message = "start" };

        var result = ResultPipeline<int>.Start(start)
            .Transform(x => x.ToString())
            .Build();

        Assert.True(result.Success);
        Assert.Equal("2", result.Data);
        Assert.Equal("trace-p", result.TraceId);
        Assert.Equal("start", result.Message);
    }

    [Fact]
    public void Pipeline_ErrorHandlerException_IsCaptured()
    {
        var result = ResultPipeline<int>.Start(EasyResult<int>.Fail("E", "bad"))
            .OnError(_ => throw new InvalidOperationException("handler broke"))
            .Build();

        Assert.False(result.Success);
        Assert.Equal("ERROR_HANDLER_ERROR", result.Errors!.First().Code);
        Assert.Equal("handler broke", result.Errors!.First().Message);
    }

    [Fact]
    public void Pipeline_SideEffectAndStepExceptions_AreCaptured()
    {
        var tapFailed = ResultPipeline<int>.Start(1)
            .Tap(_ => throw new InvalidOperationException("tap"))
            .Build();
        var stepFailed = ResultPipeline<int>.Start(1)
            .Then(_ => throw new InvalidOperationException("step"))
            .Build();
        var finallyCalled = false;

        var result = ResultPipeline<int>.Start(EasyResult<int>.Fail("E", "x"))
            .OnError(errs => EasyResult<int>.Fail(errs))
            .Finally(_ => { finallyCalled = true; throw new InvalidOperationException("ignored"); })
            .Build();

        Assert.Equal("SIDE_EFFECT_ERROR", tapFailed.Errors!.First().Code);
        Assert.Equal("PIPELINE_ERROR", stepFailed.Errors!.First().Code);
        Assert.True(finallyCalled);
        Assert.False(result.Success);
    }

    // ===== Business rules =====

    [Fact]
    public void BusinessRuleValidator_CollectsViolations()
    {
        var validator = new BusinessRuleValidator<int>()
            .AddRule("Positive", x => x > 0, "NEGATIVE", "Must be positive")
            .AddRule("Even", x => x % 2 == 0, "ODD", "Must be even");

        var ok = validator.Validate(4);
        var failed = validator.Validate(-3);

        Assert.True(ok.Success);
        Assert.False(failed.Success);
        Assert.Equal(2, failed.Errors!.Count());
        Assert.Contains(failed.Errors!, e => e.Code == "NEGATIVE");
        Assert.Contains(failed.Errors!, e => e.Code == "ODD");
    }

    // ===== Context =====

    [Fact]
    public void FromHttpContext_RedactsSensitiveHeadersByDefault()
    {
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "trace-h";
        context.Request.Path = "/api/items";
        context.Request.Headers["Authorization"] = "Bearer super-secret-token";
        context.Request.Headers["Cookie"] = "session=abc";
        context.Request.Headers["X-Api-Key"] = "secret-key";
        context.Request.Headers["X-Tenant-Id"] = "tenant-7";
        context.Request.Headers["User-Agent"] = "TestAgent";

        var result = EasyResultWithContext<int>.FromHttpContext(EasyResult<int>.Ok(10), context);

        Assert.True(result.Success);
        Assert.Equal("tenant-7", result.Context!.TenantId);
        Assert.Equal("trace-h", result.Context.CorrelationId);
        Assert.Equal("/api/items", result.Context.RequestPath);
        Assert.Equal("[REDACTED]", result.Context.Headers["Authorization"]);
        Assert.Equal("[REDACTED]", result.Context.Headers["Cookie"]);
        Assert.Equal("[REDACTED]", result.Context.Headers["X-Api-Key"]);
        Assert.Equal("TestAgent", result.Context.Headers["User-Agent"]);
    }

    [Fact]
    public void FromHttpContext_SupportsCustomSensitiveHeaders()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Custom-Secret"] = "hidden";
        context.Request.Headers["Authorization"] = "Bearer kept";

        var result = EasyResultWithContext<int>.FromHttpContext(
            EasyResult<int>.Ok(1),
            context,
            sensitiveHeaders: new[] { "X-Custom-Secret" });

        Assert.Equal("[REDACTED]", result.Context!.Headers["X-Custom-Secret"]);
        Assert.Equal("Bearer kept", result.Context.Headers["Authorization"]);
    }
}
