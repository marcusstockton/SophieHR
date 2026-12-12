using System.ComponentModel.DataAnnotations;

namespace SophieHR.Api.Models.DTOs.User
{
    public class RefreshTokenRequest
    {
        [Required]
        public string RefreshToken { get; set; }
    }
}
