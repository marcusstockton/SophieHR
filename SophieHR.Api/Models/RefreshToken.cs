namespace SophieHR.Api.Models
{
    public class RefreshToken
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public Guid FamilyId { get; set; }
        public string TokenHash { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime? RevokedAtUtc { get; set; }
        public string ReplacedByTokenHash { get; set; }
        public Guid ConcurrencyStamp { get; set; }

        public ApplicationUser User { get; set; }
    }
}
