namespace ECommerce.Infrastructure.Configuration;

public class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    public string DefaultConnection { get; set; } = null!;
}
