using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
//localhost:5121

// Add services to the container.
builder.Services.AddControllersWithViews();

//vasl kardan ProductWeb be KeyCloak
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie()//بعد از اینکه کاربر با موفقیت در Keycloak احراز هویت شد، ProductWeb یک Cookie برای خودش ایجاد می‌کنه تا درخواست‌های بعدی کاربر نیاز به ورود مجدد نداشته باشن.
    .AddOpenIdConnect(options =>//این قسمت ارتباط ProductWeb با Keycloak رو برقرار می‌کنه.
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
