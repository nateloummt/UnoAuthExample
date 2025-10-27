namespace KitchenScratch.Presentation;

using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using KitchenScratch.Client;

// Define DTO for the response (can be a file-local class)
file class UserProfile
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
}

public partial record MainModel
{
    private INavigator _navigator;
    private IAuthenticationService _authentication;
    private KitchenScratchClient _client;
    private ILogger _logger;

    public MainModel(
        IStringLocalizer localizer,
        IOptions<AppConfig> appInfo,
        IAuthenticationService authentication,
        INavigator navigator,
        KitchenScratchClient client,
        ILogger<MainModel> logger)
    {
        _navigator = navigator;
        _authentication = authentication;
        _client = client;
        _logger = logger;

        Title = "Main";
        Title += $" - {localizer["ApplicationName"]}";
        Title += $" - {appInfo?.Value?.Environment}";
    }

    public string? Title { get; }

    public IState<string> Name => State<string>.Value(this, () => string.Empty);

    // --- Properties for API call ---
    public IState<string> ProfileInfo => State<string>.Value(this, () => "Click 'Get Profile' to test authentication.");

    public async Task GetProfile()
    {
        await ProfileInfo.SetAsync("Loading...");

        try
        {
            // The client now has the "Authorization: Bearer <token>" header
            var profile = await _client.Api.Account.Profile.GetAsync();

            if (profile is not null)
            {
                await ProfileInfo.SetAsync($"Success! User: {profile.Email} (ID: {profile.Id})");
                _logger.LogInformation("Successfully retrieved profile.");
            }
            else
            {
                await ProfileInfo.SetAsync("Failed to parse profile response.");
                _logger.LogWarning("Failed to parse profile response.");
            }
        }
        catch (Exception ex)
        {
            await ProfileInfo.SetAsync("Error connecting to server. Is the server running?");
            _logger.LogError(ex, "Error getting profile");
        }
    }

    public async Task GoToSecond()
    {
        var name = await Name;
        await _navigator.NavigateViewModelAsync<SecondModel>(this, data: new Entity(name!));
    }

    public async ValueTask Logout(CancellationToken token)
    {
        // Clear profile info on logout
        await ProfileInfo.SetAsync("Click 'Get Profile' to test authentication.");
        await _authentication.LogoutAsync(token);
    }
}
