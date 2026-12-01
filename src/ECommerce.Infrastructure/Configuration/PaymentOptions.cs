namespace ECommerce.Infrastructure.Configuration;

public class PaymentOptions
{
    public const string SectionName = "Payment";

    public StripeOptions Stripe { get; set; } = null!;
}

public class StripeOptions
{
    public string SecretKey { get; set; } = null!;
    public string PublishableKey { get; set; } = null!;
}
