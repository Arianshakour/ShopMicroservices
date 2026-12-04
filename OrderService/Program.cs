using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OrderService.Data;
using OrderService.Messaging;
using OrderService.Services;
using RabbitMQ.Client;
using System.Security.Claims;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("OrderDb")));


//builder.Services.AddHttpClient<IServiceTokenProvider, ServiceTokenProvider>();//این کد ServiceTokenProvider رو به‌صورت Transient ثبت می‌کنه
//baraye modiriat hamzamani code bala shod code haye paein
//تفاوت اینه که قبلی هر بار TokenProvider جدید می‌ساخت، ولی جدید فقط یک نمونه مشترک از TokenProvider داره.
builder.Services.AddHttpClient("Keycloak", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton<IServiceTokenProvider>(sp =>
{
    var factory = sp.GetRequiredService<IHttpClientFactory>();
    var httpClient = factory.CreateClient("Keycloak");

    var configuration = sp.GetRequiredService<IConfiguration>();

    return new ServiceTokenProvider(httpClient, configuration);
});



//ba in ziri mitoonim ba HttpClient az yek service be api yek service dg darkhast http bezanim
//builder.Services.AddHttpClient("ProductService", client =>
//{
//    client.BaseAddress = new Uri("http://localhost:5090/");
//})
//chon role set kardim va automat token az keycloak migire code bala comment shod
builder.Services.AddTransient<ServiceTokenHandler>();

builder.Services.AddHttpClient("ProductService", client =>
{
    client.BaseAddress = new Uri("http://localhost:5090/");
})
.AddHttpMessageHandler<ServiceTokenHandler>()
.AddStandardResilienceHandler(options =>//nasbe package Microsoft.Extensions.Http.Resilience
{
    // Retry
    options.Retry.MaxRetryAttempts = 3;//3 bar talash mojadad mikone
    options.Retry.Delay = TimeSpan.FromSeconds(2);//faselash 2 sanias

    // Circuit Breaker
    options.CircuitBreaker.FailureRatio = 0.5;
    options.CircuitBreaker.MinimumThroughput = 5;
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
    //tarjome 4 khat bala
    //age 5 ta request bere dar baze 30sanie va hadeaqal nesfesh khata bokhore ta 15 sanie request jadid ra obur nemide

    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);//tanzim timeout
});

//InventoryService
builder.Services.AddHttpClient("InventoryService", client =>
{
    client.BaseAddress = new Uri("http://localhost:5091/");
})
.AddStandardResilienceHandler(options =>//In method ba nasb package Resilience qabeliat haye Rate Limiter - Timeout - Retry - Circuit Breaker dad behemoon
 {
     options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(60);//set kardan kole zaman entezar

     options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);//set kardan kol zaman har talash masalan 3 retry 10 sanie

     options.Retry.MaxRetryAttempts = 3;//kolan 3 bar retry mikone

     options.Retry.Delay = TimeSpan.FromSeconds(2);//fasele beine retry ha 2 sanie hast

     options.CircuitBreaker.FailureRatio = 0.5;
     options.CircuitBreaker.MinimumThroughput = 10;
     options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
     options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
     //اگر در بازه ۳۰ ثانیه، حداقل ۱۰ درخواست داشته باشیم و حداقل نیمی از آن‌ها شکست بخورند، Circuit Breaker فعال می‌شه
 });

//config vasl shodan be RabbitMQ
builder.Services.AddSingleton<IConnection>(sp =>
{
    var factory = new ConnectionFactory
    {
        HostName = "localhost",
        UserName = "guest",
        Password = "guest"
    };

    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});


builder.Services.AddSingleton<RabbitMqPublisher>();

builder.Services.AddScoped<OutboxService>();


//Add Rate Limit
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("OrderPolicy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromSeconds(10);
        limiterOptions.QueueLimit = 0;
        limiterOptions.AutoReplenishment = true;
    });

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});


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
            ValidAudience = "order-service",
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

var app = builder.Build();


//Add Rate Limit
app.UseRateLimiter();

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
