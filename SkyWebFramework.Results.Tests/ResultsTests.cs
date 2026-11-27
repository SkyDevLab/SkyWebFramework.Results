using Microsoft.AspNetCore.Mvc;
using SkyWebFramework.Results;

namespace SkyWebFramework.Results.Tests;

public class ResultsTests
{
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

        Assert.False(notFound.Success);
        Assert.Equal("NOT_FOUND", notFound.Errors!.First().Code);
        Assert.Equal("VALIDATION_ERROR", validation.Errors!.First().Code);
        Assert.Equal("Email", validation.Errors!.First().Field);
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
}
