using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantCarol.Infrastructure.ExceptionHandling;

namespace RestaurantCarol.Tests;

/// <summary>
/// The middleware turns every exception type into the right HTTP code.
/// </summary>
public class ExceptionHandlingMiddlewareTests
{
    private static async Task<(int Status, string Message)> RunWithAsync(Exception exceptionToThrow)
    {
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw exceptionToThrow,
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, json.RootElement.GetProperty("message").GetString()!);
    }

    [Fact]
    public async Task NotFoundException_Returns404_WithItsMessage()
    {
        var (status, message) = await RunWithAsync(new ItemNotFoundException("Dish", 7));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        Assert.Equal("Dish with key '7' was not found.", message);
    }

    [Fact]
    public async Task BadRequestException_Returns400_WithItsMessage()
    {
        var (status, message) = await RunWithAsync(new ValidationBadRequestException("Insufficient stock."));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Insufficient stock.", message);
    }

    [Fact]
    public async Task UnexpectedException_Returns500_WithoutLeakingDetails()
    {
        var (status, message) = await RunWithAsync(new InvalidOperationException("Invalid column name 'IdDish'"));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.DoesNotContain("IdDish", message);
    }

    [Fact]
    public async Task NoException_LeavesResponseUntouched()
    {
        var middleware = new ExceptionHandlingMiddleware(
            ctx => { ctx.Response.StatusCode = StatusCodes.Status204NoContent; return Task.CompletedTask; },
            NullLogger<ExceptionHandlingMiddleware>.Instance);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status204NoContent, context.Response.StatusCode);
    }
}
