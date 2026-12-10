using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using ProductWeb;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
//localhost:5121

// Add services to the container.
builder.Services.AddControllersWithViews();

//این HttpClient برای ارسال درخواست Refresh به Keycloak استفاده می‌شه.
builder.Services.AddHttpClient("Keycloak", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});


//vasl kardan ProductWeb be KeyCloak
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    }).AddCookie(options =>//بعد از اینکه کاربر با موفقیت در Keycloak احراز هویت شد، ProductWeb یک Cookie برای خودش ایجاد می‌کنه تا درخواست‌های بعدی کاربر نیاز به ورود مجدد نداشته باشن.
    {
        options.Cookie.Name = ".ProductWeb.Auth";

        options.Events.OnValidatePrincipal = async context =>
        {
            //یعنی شناسه نشست کاربر در Keycloak.
            //Session ID
            var sid = context.Principal?.FindFirst("sid")?.Value;

            Console.WriteLine($"SID: {sid}");

            if (string.IsNullOrEmpty(sid))
                return;
    
            var services = context.HttpContext.RequestServices;
    
            var lockProvider =
                services.GetRequiredService<RefreshLockProvider>();
    
            var userLock = lockProvider.GetLock(sid);
    
            await userLock.WaitAsync();
    
            try
            {
                // آخرین توکن ذخیره‌شده برای این نشست
                var cachedTokens = lockProvider.GetTokens(sid);
    
                var refreshToken =
                    cachedTokens?.RefreshToken ??
                    context.Properties.GetTokenValue("refresh_token");
    
                if (string.IsNullOrEmpty(refreshToken))
                    return;
    
                var expiration = cachedTokens?.ExpiresAt;
    
                if (expiration == null)
                {
                    var expiresAt =
                        context.Properties.GetTokenValue("expires_at");
    
                    if (DateTimeOffset.TryParse(expiresAt, out var parsed))
                        expiration = parsed;
                }
    
                // اگر توکن هنوز معتبر است، Refresh لازم نیست
                if (expiration > DateTimeOffset.UtcNow.AddMinutes(1))
                {
                    if (cachedTokens != null)
                    {
                        StoreNewTokens(
                            context,
                            cachedTokens.AccessToken,
                            cachedTokens.RefreshToken,
                            cachedTokens.ExpiresAt);
                    }
    
                    return;
                }
    
                // ارسال درخواست Refresh به Keycloak
                var factory =
                    services.GetRequiredService<IHttpClientFactory>();
    
                var configuration =
                    services.GetRequiredService<IConfiguration>();
    
                var httpClient = factory.CreateClient("Keycloak");
    
                var content = new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["client_id"] = "product-web",
                        ["client_secret"] =
                            configuration["Keycloak:ClientSecret"]!,
                        ["refresh_token"] = refreshToken
                    });
    
                var response = await httpClient.PostAsync(
                    "http://localhost:8081/realms/ShopRealm/protocol/openid-connect/token",
                    content);
    
                //Test refresh token
                Console.WriteLine($"Refresh Token Response: {(int)response.StatusCode}");
    
                if (!response.IsSuccessStatusCode)
                    return;
    
                using var document = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync());
    
                var root = document.RootElement;
    
                var newAccessToken =
                    root.GetProperty("access_token").GetString()!;
    
                var expiresIn =
                    root.GetProperty("expires_in").GetInt32();
    
                var newRefreshToken =
                    root.TryGetProperty("refresh_token", out var tokenElement)
                        ? tokenElement.GetString()!
                        : refreshToken;
    
                var newExpiration =
                    DateTimeOffset.UtcNow.AddSeconds(expiresIn);
    
                var newTokens = new RefreshedTokens(
                    newAccessToken,
                    newRefreshToken,
                    newExpiration);
    
                // ذخیره توکن جدید برای درخواست‌های دیگر همین نشست
                lockProvider.SetTokens(sid, newTokens);
    
                StoreNewTokens(
                    context,
                    newAccessToken,
                    newRefreshToken,
                    newExpiration);
            }
            finally
            {
                userLock.Release();
            }
        };
    }).AddOpenIdConnect(options =>//این قسمت ارتباط ProductWeb با Keycloak رو برقرار می‌کنه.
        {
            options.Authority = "http://localhost:8081/realms/ShopRealm";
    
            options.ClientId = "product-web";
            options.ClientSecret = builder.Configuration["Keycloak:ClientSecret"];
    
            options.ResponseType = "code";//برای ورود، از روش Authorization Code استفاده می‌کنیم
    
            options.SaveTokens = true;
    
            options.RequireHttpsMetadata = false;
    
            options.GetClaimsFromUserInfoEndpoint = true;
    
            options.Scope.Add("profile");
            options.Scope.Add("email");
    
            options.TokenValidationParameters.NameClaimType = "preferred_username";
        });

builder.Services.AddAuthorization();

//تمام درخواست‌های این برنامه باید به یک نمونه مشترک از RefreshLockProvider دسترسی داشته باشند تا قفل هر کاربر را با هم به اشتراک بگذارند.
builder.Services.AddSingleton<RefreshLockProvider>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();


//Method komaki baraye Refresh Token
static void StoreNewTokens(
    CookieValidatePrincipalContext context,
    string accessToken,
    string refreshToken,
    DateTimeOffset expiresAt)
{
    var tokens = new List<AuthenticationToken>
    {
        new()
        {
            Name = "access_token",
            Value = accessToken
        },
        new()
        {
            Name = "refresh_token",
            Value = refreshToken
        },
        new()
        {
            Name = "expires_at",
            Value = expiresAt.ToString("o")
        }
    };

    var idToken = context.Properties.GetTokenValue("id_token");

    if (!string.IsNullOrEmpty(idToken))
    {
        tokens.Add(new AuthenticationToken
        {
            Name = "id_token",
            Value = idToken
        });
    }

    context.Properties.StoreTokens(tokens);

    context.ShouldRenew = true;
}
