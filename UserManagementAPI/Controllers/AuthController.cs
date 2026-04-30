using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using UserManagementAPI.Repositories;
using UserManagementAPI.Services;

namespace UserManagementAPI.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly IUserRepository _repo;
        private readonly ITokenStore _tokenStore;

        public AuthController(IUserRepository repo, ITokenStore tokenStore)
        {
            _repo = repo;
            _tokenStore = tokenStore;
        }

        // POST api/auth/token
        [HttpPost("token")]
        public async Task<IActionResult> Token([FromBody] LoginRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
                return BadRequest(new { Message = "username and password required" });

            // Find user by email (username assumed to be email)
            var user = await _repo.FindByEmailAsync(req.Username);
            if (user == null) return Unauthorized();

            // verify password
            var hashed = ComputeHash(req.Password);
            if (!string.Equals(hashed, user.PasswordHash, StringComparison.Ordinal)) return Unauthorized();

            var jwtKey = HttpContext.RequestServices.GetService(typeof(Microsoft.Extensions.Configuration.IConfiguration))
                         as Microsoft.Extensions.Configuration.IConfiguration;
            var secret = jwtKey?["Jwt:Key"] ?? "change_this_secret_for_production";
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var jti = Guid.NewGuid().ToString();
            var claims = new[] {
                new Claim(JwtRegisteredClaimNames.Sub, user.Email),
                new Claim("uid", user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, jti)
            };

            var token = new JwtSecurityToken(
                issuer: null,
                audience: null,
                claims: claims,
                expires: DateTime.UtcNow.AddHours(1),
                signingCredentials: creds
            );

            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

            // store the token id so it can be validated and revoked
            await _tokenStore.AddTokenAsync(jti);

            return Ok(new { access_token = tokenString, token_type = "bearer", expires_in = 3600 });
        }

        // POST api/auth/revoke
        [HttpPost("revoke/{jti}")]
        public async Task<IActionResult> Revoke(string jti)
        {
            await _tokenStore.RevokeTokenAsync(jti);
            return NoContent();
        }

        private static string ComputeHash(string input)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(input);
            var hash = sha.ComputeHash(bytes);
            return Convert.ToBase64String(hash);
        }

        public class LoginRequest
        {
            public string Username { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }
    }
}
