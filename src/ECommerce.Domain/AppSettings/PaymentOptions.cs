namespace ECommerce.Domain.AppSettings;

public class PaymentOptions
{
    public const string SectionName = "Payment";

    public StripeOptions Stripe { get; set; } = null!;
}

public class StripeOptions
{
    public const string SectionName = "Stripe";

    public string SecretKey { get; set; } = null!;
    public string PublishableKey { get; set; } = null!;
}