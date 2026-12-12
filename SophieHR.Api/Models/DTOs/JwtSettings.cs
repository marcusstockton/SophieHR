namespace SophieHR.Api.Models
{
    public class JwtSettings
    {
        public bool ValidateIssuerSigningKey { get; set; }
        public string IssuerSigningKey { get; set; }

        public bool ValidateIssuer { get; set; } = true;

        public string ValidIssuer { get; set; }

        public bool ValidateAudience { get; set; } = true;

        public string ValidAudience { get; set; }

        public bool RequireExpirationTime { get; set; }

        public bool ValidateLifetime { get; set; } = true;

        public int AccessTokenLifetimeMinutes { get; set; } = 15;

        public int RefreshTokenLifetimeDays { get; set; } = 30;
    }
}