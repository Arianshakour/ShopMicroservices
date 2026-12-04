using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProductService.Data;
using System.Security.Claims;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContext<ProductDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ProductDb")));



//JWT
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "http://localhost:8081/realms/ShopRealm";//Address KeyCloak

        options.RequireHttpsMetadata = false;
        options.MapInboundClaims = false;//baraye ineke asp.netcore tanzimat pishfarz khodesh dar nam gozario nagire
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidAudience = "product-service",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var identity = context.Principal?.Identity as ClaimsIdentity;

                var realmAccess = context.Principal?
                    .FindFirst("realm_access")?.Value;

                if (identity != null && !string.IsNullOrEmpty(realmAccess))
                {
                    using var document = JsonDocument.Parse(realmAccess);

                    if (document.RootElement.TryGetProperty("roles", out var roles))
                    {
                        foreach (var role in roles.EnumerateArray())
                        {
                            var roleName = role.GetString();

                            if (!string.IsNullOrEmpty(roleName))
                            {
                                identity.AddClaim(
                                    new Claim(ClaimTypes.Role, roleName));
                            }
                        }
                    }
                }

                return Task.CompletedTask;
            }
        };
    });

//in baes mishe request az order ba token khode order-service betone be product dastresi dashte bashe
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ProductRead", policy =>
    {
        policy.RequireAssertion(context =>
            context.User.IsInRole("Customer") ||
            context.User.IsInRole("Admin") ||
            context.User.FindFirst("azp")?.Value == "order-service-client"
        );
    });
});



var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
