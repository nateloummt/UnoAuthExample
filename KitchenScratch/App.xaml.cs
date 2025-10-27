using Uno.Resizetizer;
using System.Net.Http.Json;
using KitchenScratch.Client;

namespace KitchenScratch;

public partial class App : Application
{
    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        this.InitializeComponent();
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            // Add navigation support for toolkit controls such as TabBar and NavigationView
            .UseToolkitNavigation()
            .Configure(host => host
#if DEBUG
                // Switch to Development environment when running in DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(configure: (context, logBuilder) =>
                {
                    // Configure log levels for different categories of logging
                    logBuilder
                        .SetMinimumLevel(
                            context.HostingEnvironment.IsDevelopment() ?
                                LogLevel.Information :
                                LogLevel.Warning)

                        // Default filters for core Uno Platform namespaces
                        .CoreLogLevel(LogLevel.Warning);

                    // Uno Platform namespace filter groups
                    // Uncomment individual methods to see more detailed logging
                    //// Generic Xaml events
                    //logBuilder.XamlLogLevel(LogLevel.Debug);
                    //// Layout specific messages
                    //logBuilder.XamlLayoutLogLevel(LogLevel.Debug);
                    //// Storage messages
                    //logBuilder.StorageLogLevel(LogLevel.Debug);
                    //// Binding related messages
                    //logBuilder.XamlBindingLogLevel(LogLevel.Debug);
                    //// Binder memory references tracking
                    //logBuilder.BinderMemoryReferenceLogLevel(LogLevel.Debug);
                    //// DevServer and HotReload related
                    //logBuilder.HotReloadCoreLogLevel(LogLevel.Information);
                    //// Debug JS interop
                    //logBuilder.WebAssemblyLogLevel(LogLevel.Debug);

                }, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                // Enable localization (see appsettings.json for supported languages)
                .UseLocalization()
                .UseHttp((context, services) => {
#if DEBUG
                // DelegatingHandler will be automatically injected
                services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif
                services.AddKiotaClient<KitchenScratchClient>(
                    context,
                    options: new EndpointOptions { Url = "http://localhost:5038" }
                );
})
                .UseAuthentication(auth =>
                    auth.AddCustom(custom =>
                        custom
                            .Login(async (sp, dispatcher, credentials, cancellationToken) =>
                            {
                                var logger = sp.GetRequiredService<ILogger<App>>();

                                // We need an HttpClient to call the server
                                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();

                                var httpClient = httpClientFactory.CreateClient("Default");

                                // Get email and password from credentials
                                if (!(credentials?.TryGetValue("Username", out var email) ?? false) ||
                                    !(credentials?.TryGetValue("Password", out var password) ?? false))
                                {
                                    logger.Log(LogLevel.Information, "Could not find email or password, but found these values: {Values}", string.Join(", ", credentials.Keys));
                                    // Not enough info to log in
                                    return default;
                                }

                                logger.Log(LogLevel.Information, "Found email and password");
                                var loginRequest = new { Email = email, Password = password };

                                try
                                {
                                    // Call your Blazor server's API
                                    var response = await httpClient.PostAsJsonAsync("api/authentication/login", loginRequest, cancellationToken);

                                    if (response.IsSuccessStatusCode)
                                    {
                                        logger.Log(LogLevel.Information, "Successfully sent login request");

                                        // Read the tokens from the response
                                        var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
                                        if (tokenResponse is null)
                                        {
                                            return default; // Failed to parse
                                        }

                                        // Return the dictionary of tokens for the Uno auth framework to store
                                        return new Dictionary<string, string>
                                        {
                                            [TokenCacheExtensions.AccessTokenKey] = tokenResponse.AccessToken,
                                            [TokenCacheExtensions.RefreshTokenKey] = tokenResponse.RefreshToken,
                                            ["Expiry"] = tokenResponse.Expiry.ToString("o") // Use ISO 8601 format
                                        };
                                    }
                                    else {
                                        logger.Log(LogLevel.Error, "Failed to send login request; response was {Response}", response.StatusCode);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    logger.Log(LogLevel.Error, "Failed to send login request {Message} {Type}", ex.Message, ex.GetType().Name);
                                    // Log the exception (using sp.GetRequiredService<ILogger>())
                                    return default;
                                }

                                // Return null/default to fail the LoginAsync method
                                return default;
                            })
                            .Refresh(async (sp, tokenDictionary, cancellationToken) =>
                            {
                                var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
                                var httpClient = httpClientFactory.CreateClient("Default");

                                if (!(tokenDictionary?.TryGetValue(TokenCacheExtensions.RefreshTokenKey, out var refreshToken) ?? false))
                                {
                                    // No refresh token available
                                    return default;
                                }

                                var refreshRequest = new { RefreshToken = refreshToken };

                                try
                                {
                                    // Call your Blazor server's API
                                    var response = await httpClient.PostAsJsonAsync("api/authentication/refresh", refreshRequest, cancellationToken);

                                    if (response.IsSuccessStatusCode)
                                    {
                                        var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
                                        if (tokenResponse is null)
                                        {
                                            return default;
                                        }

                                        // Return the new tokens
                                        return new Dictionary<string, string>
                                        {
                                            [TokenCacheExtensions.AccessTokenKey] = tokenResponse.AccessToken,
                                            [TokenCacheExtensions.RefreshTokenKey] = tokenResponse.RefreshToken,
                                            ["Expiry"] = tokenResponse.Expiry.ToString("o")
                                        };
                                    }
                                }
                                catch (Exception ex)
                                {
                                    // Log the exception
                                    return default;
                                }

                                // Return null/default to fail the Refresh method
                                return default;
                            })
                    , name: "CustomAuth")
                )
                .ConfigureServices((context, services) =>
                {
                    services.AddHttpClient("Default", client =>
                    {
                        client.BaseAddress = new Uri("http://localhost:5038");
                    });
                    // TODO: Register your services
                    //services.AddSingleton<IMyService, MyService>();
                })
                .UseNavigation(ReactiveViewModelMappings.ViewModelMappings, RegisterRoutes)
            );
        MainWindow = builder.Window;

        #if DEBUG
        MainWindow.UseStudio();
#endif
                MainWindow.SetWindowIcon();

        Host = await builder.NavigateAsync<Shell>
            (initialNavigate: async (services, navigator) =>
            {
                var auth = services.GetRequiredService<IAuthenticationService>();
                var authenticated = await auth.RefreshAsync();
                if (authenticated)
                {
                    await navigator.NavigateViewModelAsync<MainModel>(this, qualifier: Qualifiers.Nested);
                }
                else
                {
                    await navigator.NavigateViewModelAsync<LoginModel>(this, qualifier: Qualifiers.Nested);
                }
            });
    }

    private static void RegisterRoutes(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap(ViewModel: typeof(ShellModel)),
            new ViewMap<LoginPage, LoginModel>(),
            new ViewMap<MainPage, MainModel>(),
            new DataViewMap<SecondPage, SecondModel, Entity>()
        );

        routes.Register(
            new RouteMap("", View: views.FindByViewModel<ShellModel>(),
                Nested:
                [
                    new ("Login", View: views.FindByViewModel<LoginModel>()),
                    new ("Main", View: views.FindByViewModel<MainModel>(), IsDefault:true),
                    new ("Second", View: views.FindByViewModel<SecondModel>()),
                ]
            )
        );
    }
}
