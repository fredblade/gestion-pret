namespace GestionPret.Api.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "gestion-pret";
    public string Audience { get; set; } = "gestion-pret-web";
    public string SigningKey { get; set; } = "";
    public int LifetimeMinutes { get; set; } = 60;
}
