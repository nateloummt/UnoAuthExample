using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using KitchenScratch.Blazor.Data;
using KitchenScratch.Blazor.Models;

[ApiController]
[Route("api/[controller]")]
public class AuthenticationController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthenticationController> _logger;

    public AuthenticationController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ILogger<AuthenticationController> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest model)
    {
        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null)
        {
            _logger.LogWarning("Invalid email \"{}\"", model.Email.Trim());
            return Unauthorized(new { Message = "Invalid email or password." });
        }

        // Use CheckPasswordSignInAsync for API login (doesn't set a cookie)
        var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            _logger.LogWarning("Invalid password.");
            return Unauthorized(new { Message = "Invalid email or password." });
        }

        // Generate tokens
        var (accessToken, expiry) = GenerateJwtToken(user);
        var refreshToken = GenerateRefreshToken(user);

        // You should save the refreshToken in your database, associated with the user,
        // so you can validate it and revoke it later.
        // For this example, we'll just issue it.

        return Ok(new TokenResponse
        {
            AccessToken = accessToken,
            Expiry = expiry,
            RefreshToken = refreshToken
        });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest model)
    {
        var principal = GetPrincipalFromExpiredToken(model.RefreshToken);
        if (principal?.Identity?.Name is null)
        {
            return BadRequest(new { Message = "Invalid refresh token." });
        }

        var user = await _userManager.FindByNameAsync(principal.Identity.Name);
        if (user == null)
        {
            return BadRequest(new { Message = "Invalid refresh token." });
        }

        // Here, you should check if the refresh token is valid (e.g., exists in your DB)
        // For this example, we just re-issue tokens.

        var (newAccessToken, newExpiry) = GenerateJwtToken(user);
        var newRefreshToken = GenerateRefreshToken(user);

        return Ok(new TokenResponse
        {
            AccessToken = newAccessToken,
            Expiry = newExpiry,
            RefreshToken = newRefreshToken
        });
    }

    private (string token, DateTime expiry) GenerateJwtToken(ApplicationUser user)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]
            ?? throw new InvalidOperationException("JWT Key is not configured.")));

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            // Add other claims (like roles) here
        };

        var expiryInMinutes = Convert.ToDouble(jwtSettings["ExpiryInMinutes"] ?? "60");
        var expiry = DateTime.UtcNow.AddMinutes(expiryInMinutes);

        var token = new JwtSecurityToken(
            issuer: jwtSettings["Issuer"],
            audience: jwtSettings["Audience"],
            claims: claims,
            expires: expiry,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        return (new JwtSecurityTokenHandler().WriteToken(token), expiry);
    }

    // A refresh token is typically a long-lived token.
    // For production, this should be a cryptographically secure random string
    // stored in a database table against the user ID.
    // For simplicity here, we'll generate a long-lived JWT.
    private string GenerateRefreshToken(ApplicationUser user)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]
            ?? throw new InvalidOperationException("JWT Key is not configured.")));

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var expiryInDays = Convert.ToDouble(jwtSettings["RefreshExpiryInDays"] ?? "7");

        var token = new JwtSecurityToken(
            issuer: jwtSettings["Issuer"],
            audience: jwtSettings["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(expiryInDays), // Long expiry
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private ClaimsPrincipal? GetPrincipalFromExpiredToken(string token)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var tokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = true,
            ValidateIssuer = true,
            ValidAudience = jwtSettings["Audience"],
            ValidIssuer = jwtSettings["Issuer"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!)),
            ValidateLifetime = false // We don't check expiry here because we expect an expired token
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        try
        {
            var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out var securityToken);
            if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
            {
                return null;
            }
            return principal;
        }
        catch
        {
            return null;
        }
    }
}
