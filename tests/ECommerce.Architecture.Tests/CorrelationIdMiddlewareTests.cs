using ECommerce.Api.Middleware;
using Microsoft.AspNetCore.Http;

namespace ECommerce.Architecture.Tests;

public sealed class CorrelationIdMiddlewareTests
{
    [Theory]
    [InlineData("client-id")]
    [InlineData("client_id-123")]
    [InlineData("ABC123")]
    public async Task ValidIncomingCorrelationIdIsPreserved(string correlationId)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = correlationId;
        var middleware = new CorrelationIdMiddleware(NextAsync);

        await middleware.InvokeAsync(context);

        Assert.Equal(correlationId, context.Items[CorrelationIdMiddleware.ItemKey]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid id")]
    [InlineData("id/with/slashes")]
    [InlineData("id.with.dots")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345")]
    public async Task InvalidIncomingCorrelationIdIsReplaced(string correlationId)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = correlationId;
        var middleware = new CorrelationIdMiddleware(NextAsync);

        await middleware.InvokeAsync(context);

        var generatedId = Assert.IsType<string>(
            context.Items[CorrelationIdMiddleware.ItemKey]);
        Assert.True(Guid.TryParse(generatedId, out _));
    }

    [Fact]
    public async Task CorrelationIdIsAddedToHttpContextItems()
    {
        var context = new DefaultHttpContext();
        var middleware = new CorrelationIdMiddleware(NextAsync);

        await middleware.InvokeAsync(context);

        Assert.True(context.Items.TryGetValue(
            CorrelationIdMiddleware.ItemKey,
            out var value));
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<string>(value)));
    }

    private static Task NextAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status200OK;
        return Task.CompletedTask;
    }
}
