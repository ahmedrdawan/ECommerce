namespace ECommerce.Domain.AppSettings;

public class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    public string DefaultConnection { get; set; } = null!;
}
