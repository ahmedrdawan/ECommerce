using System.Globalization;
using ECommerce.Api.Middleware;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.SeedData;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;

namespace ECommerce.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
            {
                Title = "ECommerce API",
                Version = "v1"
            });
        });
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        builder.Services.AddSerilog((services, configuration) =>
        {
            configuration
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
                .ReadFrom.Services(services)
                .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
                .ReadFrom.Configuration(builder.Configuration);

            var seqServerUrl = builder.Configuration["Seq:ServerUrl"];
            if (!string.IsNullOrWhiteSpace(seqServerUrl))
            {
                configuration.WriteTo.Seq(
                    seqServerUrl,
                    formatProvider: CultureInfo.InvariantCulture);
            }
        }); 

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            {
                await DevelopmentDatabaseInitializer.MigrateAndSeedAsync(app.Services);
            }
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "ECommerce API v1");
            });
        }
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging();

        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthorization();

        app.MapGet("/api/health", () => TypedResults.Ok(new
            {
                status = "Healthy",
                applicationName = "ECommerce.Api"
            }))
            .WithName("GetHealth")
            .WithSummary("Check API health")
            .WithDescription("Returns the API status and application name without checking database availability.");

        app.MapControllers();
        app.Run();
    }
}
