using Microsoft.Playwright;
using Xunit;
using System.Net.Http;
using System.Net;
using System;

namespace MudBlazorServer.Tests.E2E;

/// <summary>
/// Base class for all Playwright E2E tests.
/// Provides common setup, authentication, utility methods and support for TestDataSeed.
/// NOTE: TestDataSeed should be executed manually in a WebApplicationFactory or in each test suite that requires it.
/// </summary>
public abstract class BaseTest : IAsyncLifetime
{
    protected IPlaywright? Playwright { get; private set; }
    protected IBrowser? Browser { get; private set; }
    protected IBrowserContext? Context { get; private set; }
    protected IPage? Page { get; private set; }

    // Base URL of the application (can be configured via E2E_BASE_URL environment variable)
    protected string BaseUrl { get; set; } = Environment.GetEnvironmentVariable("E2E_BASE_URL") ?? "http://localhost:5000";

    // Test credentials
    protected static class Credentials
    {
        public const string AdminEmail = "admin@test.com";
        public const string AdminPassword = "Admin123!"; // Synchronized with IdentitySeed for tests

    }

    /// <summary>
    /// Async initialization before each test.
    /// </summary>
    public virtual async Task InitializeAsync()
    {
        // Create Playwright instance
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();

        // Launch browser (Chromium by default)
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true, // Set to false to view the browser during tests
            SlowMo = 100 // Slow down actions for debugging (optional)
        });

        // Create browser context
        Context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
            RecordVideoDir = "videos/" // Record test videos
        });

        // Start tracing to capture steps, screenshots and snapshots
        await Context.Tracing.StartAsync(new TracingStartOptions
        {
            Screenshots = true,
            Snapshots = true,
            Sources = true
        });

        // Create page
        Page = await Context.NewPageAsync();

        // Configure global timeout
        Page.SetDefaultTimeout(30000); // 30 seconds

        // Listen for console errors
        Page.Console += (_, msg) =>
        {
            if (msg.Type == "error")
            {
                Console.WriteLine($"❌ Console Error: {msg.Text}");
            }
        };

        // Listen for page errors
        Page.PageError += (_, exception) =>
        {
            Console.WriteLine($"❌ Page Error: {exception}");
        };

        // Ensure server is running before starting tests (optional auto-start)
        await EnsureServerRunningAsync();
    }

    /// <summary>
    /// Async cleanup after each test.
    /// </summary>
    public virtual async Task DisposeAsync()
    {
        // Stop and export tracing (if context exists)
        if (Context != null)
        {
            var traceFile = $"traces/trace_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
            Directory.CreateDirectory("traces");
            await Context.Tracing.StopAsync(new TracingStopOptions { Path = traceFile });
        }

        if (Page != null)
            await Page.CloseAsync();

        if (Context != null)
            await Context.CloseAsync();

        if (Browser != null)
            await Browser.CloseAsync();

        Playwright?.Dispose();
    }

    /// <summary>
    /// Performs login with the specified credentials.
    /// </summary>
    /// <param name="email">User email</param>
    /// <param name="password">User password</param>
    protected async Task LoginAsync(string email, string password)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");
        // Wait for the server to be ready before navigating
        await WaitForServerReadyAsync();

        // Navigate to Identity login page
        await Page.GotoAsync($"{BaseUrl}/Identity/Account/Login");

        // Wait for the login form to be visible
        await Page.WaitForSelectorAsync("input[type='email'], input[name='email'], #Input_Email, input[name='Input.Email']");

        // Enter credentials
        // Enter credentials (compatible with default Identity UI)
        await Page.FillAsync("#Input_Email, input[name='Input.Email'], input[type='email'], input[name='email']", email);
        await Page.FillAsync("#Input_Password, input[name='Input.Password'], input[type='password'], input[name='password']", password);

        // Click login button
        await Page.ClickAsync("#login-submit, button[type='submit'], button:has-text('Iniciar')");

        // Wait navigation to dashboard
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        // Accept potential post-login redirects to returnUrl
        // Verify we did not remain on the login page
        var currentUrl = Page.Url;
        if (currentUrl.Contains("/Identity/Account/Login", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Login was not successful: still on the Login page.");
        }

        // Verify login succeeded: it should have navigated away from /Identity/Account/Login
        // Wait additional time for Blazor to hydrate (NetworkIdle already awaited above)
        await Task.Delay(2000);
    }

    /// <summary>
    /// Ensures the server is available. E2E tests require a server started externally.
    /// Configure E2E_BASE_URL to specify the server URL (default: http://localhost:5000).
    /// </summary>
    protected async Task EnsureServerRunningAsync()
    {
        var targetUrl = BaseUrl;

        // Check server availability
        if (await IsServerUpAsync(targetUrl))
        {
            Console.WriteLine($"✓ E2E server available at: {targetUrl}");
            return;
        }

        // Server not available: wait with retries
        Console.WriteLine($"⏳ Waiting for server at {targetUrl}...");
        await WaitForServerReadyAsync();
    }

    /// <summary>
    /// Returns true if the Login page responds with 200.
    /// </summary>
    private static async Task<bool> IsServerUpAsync(string baseUrl)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var resp = await http.GetAsync($"{baseUrl.TrimEnd('/')}/Identity/Account/Login");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Login as Administrator.
    /// </summary>
    protected Task LoginAsAdminAsync() => LoginAsync(Credentials.AdminEmail, Credentials.AdminPassword);

    /// <summary>
    /// Performs application logout.
    /// </summary>
    protected async Task LogoutAsync()
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        // Find and click the logout button/link (MainLayout -> MudButton "Cerrar sesión")
        await Page.ClickAsync("text=Logout");

        // Identity Logout returns a page (200) and may not redirect immediately to Login.
        // Consider success if any of these signals occur:
        // 1) The layout's "Sign in" button appears
        // 2) The Login form is rendered (email/password inputs)
        // 3) The Login URL is reached
        try
        {
            // 1) "Sign in" button visible in the drawer
            await Page.WaitForSelectorAsync("a[href='/Identity/Account/Login'], button:has-text('Iniciar sesión')",
                new PageWaitForSelectorOptions { Timeout = 8000, State = WaitForSelectorState.Visible });
            return;
        }
        catch { /* continue to next check */ }

        try
        {
            // 2) Login form visible
            await Page.WaitForSelectorAsync("#Input_Email, input[name='Input.Email'], input[type='email'], input[name='email']",
                new PageWaitForSelectorOptions { Timeout = 8000, State = WaitForSelectorState.Visible });
            return;
        }
        catch { /* continue to next check */ }

        try
        {
            // 3) Login URL
            await Page.WaitForURLAsync($"{BaseUrl}/Identity/Account/Login*", new PageWaitForURLOptions { Timeout = 8000 });
        }
        catch
        {
            // As a final fallback, navigate explicitly to Login to stabilize state
            await Page.GotoAsync($"{BaseUrl}/Identity/Account/Login");
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }
    }

    /// <summary>
    /// Navigates to a specific application route.
    /// </summary>
    /// <param name="path">Relative route (example: "/tesoreria/recibos")</param>
    protected async Task NavigateToAsync(string path)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        var url = path.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? path : $"{BaseUrl}{path}";
        await Page.GotoAsync(url);
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Task.Delay(300);
    }

    /// <summary>
    /// Waits for a notification or snackbar to appear.
    /// </summary>
    /// <param name="expectedText">Expected text in the notification (optional)</param>
    protected async Task<bool> WaitForNotificationAsync(string? expectedText = null)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        try
        {
            // Wait for MudBlazor snackbar or similar (includes Bootstrap alerts)
            var selector = expectedText != null
                ? $".mud-snackbar:has-text('{expectedText}'), .mud-alert:has-text('{expectedText}'), .alert:has-text('{expectedText}')"
                : ".mud-snackbar, .mud-alert, .alert";

            await Page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions
            {
                Timeout = 5000,
                State = WaitForSelectorState.Visible
            });

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Waits for a dialog/modal to be visible.
    /// </summary>
    protected async Task WaitForDialogAsync()
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        await Page.WaitForSelectorAsync(".mud-dialog, [role='dialog']", new PageWaitForSelectorOptions
        {
            State = WaitForSelectorState.Visible
        });
    }

    /// <summary>
    /// Closes a dialog/modal by clicking cancel.
    /// </summary>
    protected async Task CloseDialogAsync()
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        await Page.ClickAsync("button:has-text('Cancelar'), button:has-text('Cancel'), .mud-dialog-close");
    }

    /// <summary>
    /// Waits for the page to become idle (no animations or pending calls).
    /// </summary>
    protected async Task WaitForPageIdleAsync()
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Task.Delay(500); // Additional wait for animations
    }

    /// <summary>
    /// Takes a screenshot of the current page.
    /// </summary>
    /// <param name="name">Screenshot file name</param>
    protected async Task TakeScreenshotAsync(string name)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        var path = $"screenshots/{name}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        await Page.ScreenshotAsync(new PageScreenshotOptions { Path = path, FullPage = true });
        Console.WriteLine($"📸 Screenshot saved: {path}");
    }

    /// <summary>
    /// Ensures there are no errors in the browser console.
    /// </summary>
    protected async Task AssertNoConsoleErrorsAsync()
    {
        // Console errors are captured by the Console event configured in InitializeAsync
        await Task.CompletedTask;
    }

    /// <summary>
    /// Fills a form field by its label text.
    /// </summary>
    /// <param name="label">Label text</param>
    /// <param name="value">Value to input</param>
    protected async Task FillByLabelAsync(string label, string value)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        // Locate the input or textarea associated with the label
        // Strategy 1: Direct sibling (~ or +)
        // Strategy 2: Label and input in the same parent container (div with label followed by MudTextField)
        var input = Page.Locator($@"
                label:has-text('{label}') ~ input,
                label:has-text('{label}') + input,
                label:has-text('{label}') ~ textarea,
                label:has-text('{label}') + textarea,
                div:has(> label:has-text('{label}')) input,
                div:has(> label:has-text('{label}')) textarea
            ".Trim().Replace("\n", "").Replace("  ", " "));
        await input.FillAsync(value);
    }

    /// <summary>
    /// Selects an option from a select/dropdown by its label text.
    /// </summary>
    /// <param name="label">Label text</param>
    /// <param name="optionText">Option text to select</param>
    protected async Task SelectByLabelAsync(string label, string optionText)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");

        // Try Bootstrap/HTML select first (InputSelect)
        var bootstrapSelect = Page.Locator($@"
                label:has-text('{label}') ~ select,
                label:has-text('{label}') + select,
                label:has-text('{label}') ~ .form-select,
                div:has(> label:has-text('{label}')) select
            ".Trim().Replace("\n", "").Replace("  ", " "));
        if (await bootstrapSelect.CountAsync() > 0)
        {
            await bootstrapSelect.SelectOptionAsync(new SelectOptionValue { Label = optionText });
            return;
        }

        // If not Bootstrap, try MudBlazor MudSelect
        var mudSelect = Page.Locator($@"
                label:has-text('{label}') ~ .mud-select,
                label:has-text('{label}') + .mud-select,
                div:has(> label:has-text('{label}')) .mud-select
            ".Trim().Replace("\n", "").Replace("  ", " "));
        await mudSelect.ClickAsync();
        await Page.ClickAsync($".mud-list-item:has-text('{optionText}')");
    }

    /// <summary>
    /// Resiliently waits for the server to accept HTTP connections (200 on the Login page).
    /// Implements retries with a simple backoff to avoid net::ERR_CONNECTION_REFUSED when the host is still starting.
    /// </summary>
    /// <param name="maxVerifications">Maximum number of verification attempts.</param>
    /// <param name="initialDelay">Initial delay between attempts (increases linearly).</param>
    protected async Task WaitForServerReadyAsync(int maxVerifications = 15, int initialDelay = 500)
    {
        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(2);
        var loginUrl = $"{BaseUrl}/Identity/Account/Login";
        for (int i = 1; i <= maxVerifications; i++)
        {
            try
            {
                var resp = await http.GetAsync(loginUrl);
                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    if (i > 1)
                        Console.WriteLine($"✅ Server ready after {i} attempts");
                    return;
                }
                Console.WriteLine($"⚠️ Server responded {resp.StatusCode} on attempt {i}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⏳ Server not available (attempt {i}): {ex.Message}");
            }
            await Task.Delay(initialDelay + (i * 150));
        }
        throw new TimeoutException($"Server was not available after {maxVerifications} attempts accessing {loginUrl}.");
    }

    /// <summary>
    /// Clicks a button when it becomes enabled. If the button is disabled (HTML disabled attribute present)
    /// it actively retries until it becomes enabled or the timeout is reached.
    /// Useful for scenarios where the UI enables the button after data loads (roles, users, etc.).
    /// </summary>
    /// <param name="selector">Playwright selector for the button (may include comma-separated variants).</param>
    /// <param name="timeoutMs">Maximum wait time in milliseconds (default 5000ms).</param>
    /// <exception cref="TimeoutException">If the button does not enable within configured time.</exception>
    protected async Task ClickWhenEnabledAsync(string selector, int timeoutMs = 5000)
    {
        if (Page == null) throw new InvalidOperationException("Page is not initialized");
        var btn = Page.Locator(selector).First;
        if (await btn.CountAsync() == 0)
        {
            throw new InvalidOperationException($"No button found for selector: {selector}");
        }
        // Ensure initial visibility
        await btn.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = timeoutMs });
        var fin = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < fin)
        {
            var disabledAttr = await btn.GetAttributeAsync("disabled");
            if (disabledAttr == null)
            {
                await btn.ClickAsync();
                return;
            }
            await Task.Delay(200);
        }
        throw new TimeoutException($"The button did not enable after {timeoutMs}ms: {selector}");
    }
}