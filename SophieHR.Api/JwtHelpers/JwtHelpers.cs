using Microsoft.IdentityModel.Tokens;
using SophieHR.Api.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SophieHR.Api.JwtHelpers
{
    public static class JwtHelpers
    {
        public static IEnumerable<Claim> GetClaims(this UserTokens userAccounts)
        {
            var claims = new List<Claim>
            {
                new Claim("Id", userAccounts.Id.ToString()),
                new Claim(ClaimTypes.Name, userAccounts.UserName ?? string.Empty),
                new Claim(ClaimTypes.Email, userAccounts.Email ?? string.Empty),
                new Claim(ClaimTypes.NameIdentifier, userAccounts.Id.ToString()),
                new Claim(ClaimTypes.Role, userAccounts.Role ?? string.Empty)
            };

            if (userAccounts.CompanyId.HasValue)
            {
                claims.Add(new Claim(ClaimTypes.PrimarySid, userAccounts.CompanyId.Value.ToString()));
            }

            return claims;
        }

        public static UserTokens GenTokenkey(UserTokens model, JwtSettings jwtSettings)
        {
            ArgumentNullException.ThrowIfNull(model);

            var key = System.Text.Encoding.UTF8.GetBytes(jwtSettings.IssuerSigningKey);
            var now = DateTime.UtcNow;
            var expireTime = now.AddMinutes(jwtSettings.AccessTokenLifetimeMinutes);
            var userToken = new UserTokens
            {
                ExpiredTime = expireTime,
                Token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
                    issuer: jwtSettings.ValidIssuer,
                    audience: jwtSettings.ValidAudience,
                    claims: GetClaims(model),
                    notBefore: now,
                    expires: expireTime,
                    signingCredentials: new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256))),
                UserName = model.UserName,
                Email = model.Email,
                Role = model.Role,
                Id = model.Id,
                CompanyId = model.CompanyId,
                DepartmentId = model.DepartmentId,
                ExpiryTime = expireTime - now
            };

            return userToken;
        }
    }
}