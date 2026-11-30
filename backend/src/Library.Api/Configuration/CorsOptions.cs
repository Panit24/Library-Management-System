namespace Library.Api.Configuration;

/// <summary>Origins (the React app) allowed to call the API from a browser.</summary>
public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "Frontend";

    public string[] AllowedOrigins { get; set; } = [];
}
