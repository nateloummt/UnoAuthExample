using KitchenScratch.Blazor.Data; // Your namespace for ApplicationUser
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims; // Required for ClaimTypes

[ApiController]
[Route("api/[controller]")]
// This is the most important part!
// It tells the controller to use the JWT (Bearer) scheme, not the cookie scheme.
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class AccountController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<ApplicationUser> userManager, ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Gets the profile details for the currently authenticated user.
    /// </summary>
    [HttpGet("profile")]
    public async Task<ActionResult<UserProfile>> GetProfile()
    {
        _logger.LogInformation("Getting profile");

        // The [Authorize] attribute ensures this code only runs if the token is valid.
        // We can get the user's ID from the 'sub' (subject) claim in the token.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            _logger.LogWarning("User ID is null or empty: {userId}", userId);
            return Unauthorized();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { Message = "User not found." });
        }

        // Return a "safe" object with user details.
        // NEVER return the full 'user' object, as it contains sensitive data.
        var userProfile = new UserProfile
        {
            Id = user.Id,
            Email = user.Email,
            UserName = user.UserName
        };

        return Ok(userProfile);
    }
}

public class UserProfile {
    public string Id { get; set; }
    public string Email { get; set; }
    public string UserName { get; set; }
}
