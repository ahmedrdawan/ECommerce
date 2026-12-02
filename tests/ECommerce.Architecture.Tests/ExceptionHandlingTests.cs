using System.Text.Json;
using ECommerce.Api.Exceptions;
using ECommerce.Api.Middleware;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace ECommerce.Architecture.Tests;

public sealed class ExceptionHandlingTests
{
    [Theory]
    [InlineData(typeof(NotFoundException), StatusCodes.Status404NotFound)]
    [InlineData(typeof(ConflictException), StatusCodes.Status409Conflict)]
    [InlineData(typeof(ValidationException), StatusCodes.Status400BadRequest)]
    [InlineData(typeof(DomainException), StatusCodes.Status422UnprocessableEntity)]
    [InlineData(typeof(ArgumentException), StatusCodes.Status400BadRequest)]
    [InlineData(typeof(UnauthorizedAccessException), StatusCodes.Status401Unauthorized)]
    [InlineData(typeof(ForbiddenException), StatusCodes.Status403Forbidden)]
    [InlineData(typeof(InvalidOperationException), StatusCodes.Status500InternalServerError)]
    public async Task ExceptionMapsToExpectedProblemDetailsStatus(Type exceptionType, int statusCode)
    {
        var exception = CreateException(exceptionType);
        using var response = await HandleAsync(exception, "Production");

        Assert.Equal(statusCode, response.Status);

        using var document = JsonDocument.Parse(response.Body);
        var root = document.RootElement;
        Assert.Equal(statusCode, root.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("title").GetString()));
        Assert.True(root.TryGetProperty("type", out _));
        Assert.True(root.TryGetProperty("instance", out _));
        Assert.True(root.TryGetProperty("traceId", out _));
        Assert.True(root.TryGetProperty("timestamp", out _));
    }

    [Fact]
    public async Task ValidationExceptionIncludesFieldErrors()
    {
        var exception = new ValidationException(
            "The request is invalid.",
            new Dictionary<string, string[]>
            {
                ["Price"] = ["Price must be greater than zero."]
            });

        using var response = await HandleAsync(exception, "Production");

        using var document = JsonDocument.Parse(response.Body);
        var errors = document.RootElement.GetProperty("errors");
        Assert.Equal(
            "Price must be greater than zero.",
            errors.GetProperty("Price")[0].GetString());
    }

    [Fact]
    public async Task ProductionHidesInternalExceptionDetails()
    {
        using var response = await HandleAsync(
            new InvalidOperationException("database-password-and-stack-details"),
            "Production");

        using var document = JsonDocument.Parse(response.Body);
        Assert.False(document.RootElement.TryGetProperty("detail", out var detail)
            && detail.GetString()?.Contains("database-password", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData(typeof(NotFoundException), "The requested resource was not found.")]
    [InlineData(typeof(ConflictException), "The request conflicts with the current state.")]
    public async Task ProductionUsesGenericDetailsForResourceExceptions(
        Type exceptionType,
        string expectedDetail)
    {
        var exception = CreateException(exceptionType);
        using var response = await HandleAsync(exception, "Production");

        using var document = JsonDocument.Parse(response.Body);
        Assert.Equal(expectedDetail,
            document.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task DevelopmentIncludesExceptionMessage()
    {
        using var response = await HandleAsync(
            new InvalidOperationException("development-only-message"),
            "Development");

        using var document = JsonDocument.Parse(response.Body);
        Assert.Equal("development-only-message",
            document.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnsupportedAcceptHeaderStillReturnsProblemDetails()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Environment.EnvironmentName = "Production";
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        await using var app = builder.Build();
        app.UseExceptionHandler();
        app.MapGet("/test", (HttpContext _) =>
            throw new NotFoundException("internal-database-record-id"));

        await app.StartAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test");
        request.Headers.Add("Accept", "text/html");

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);

        Assert.Equal(StatusCodes.Status404NotFound, (int)response.StatusCode);
        Assert.Equal("application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(StatusCodes.Status404NotFound,
            document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("The requested resource was not found.",
            document.RootElement.GetProperty("detail").GetString());
        Assert.False(body.Contains("internal-database-record-id", StringComparison.Ordinal));
    }

    private static Exception CreateException(Type exceptionType)
    {
        if (exceptionType == typeof(NotFoundException))
        {
            return new NotFoundException("Missing");
        }

        if (exceptionType == typeof(ConflictException))
        {
            return new ConflictException("Already exists");
        }

        if (exceptionType == typeof(ValidationException))
        {
            return new ValidationException("Invalid");
        }

        if (exceptionType == typeof(DomainException))
        {
            return new DomainException("Cannot transition");
        }

        if (exceptionType == typeof(ForbiddenException))
        {
            return new ForbiddenException();
        }

        return (Exception)Activator.CreateInstance(exceptionType)!;
    }

    private static async Task<HandledResponse> HandleAsync(
        Exception exception,
        string environmentName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        using var provider = services.BuildServiceProvider();

        var context = new DefaultHttpContext
        {
            RequestServices = provider,
            TraceIdentifier = "test-trace-id"
        };
        context.Request.Path = "/test";
        context.Response.Body = new MemoryStream();

        var environment = new TestHostEnvironment(environmentName);
        var handler = new GlobalExceptionHandler(
            NullLogger<GlobalExceptionHandler>.Instance,
            provider.GetRequiredService<IProblemDetailsService>(),
            environment);

        await handler.TryHandleAsync(context, exception, CancellationToken.None);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync();

        return new HandledResponse(context.Response.StatusCode, body);
    }

    private sealed class HandledResponse(int status, string body) : IDisposable
    {
        public int Status { get; } = status;
        public string Body { get; } = body;

        public void Dispose()
        {
        }
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ECommerce.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } =
            new PhysicalFileProvider(AppContext.BaseDirectory);
    }
}
