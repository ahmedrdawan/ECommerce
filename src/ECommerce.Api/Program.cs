using Microsoft.OpenApi;

namespace ECommerce.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddEndpointsApiExplorer();

        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ECommerce API",
                Version = "v1"
            });
        });

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "ECommerce API v1");
            });
        }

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