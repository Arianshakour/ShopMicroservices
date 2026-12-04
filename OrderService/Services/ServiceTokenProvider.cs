
using System.Text.Json;

namespace OrderService.Services
{
    public class ServiceTokenProvider : IServiceTokenProvider
    {
        //kolan in class ba methodesh be sorat automat darkhast mizanan be keycloak ta token bgiran
        //ClientId و ClientSecret رو می‌فرسته.
        //از Keycloak یک Access Token می‌گیره.
        //توکن رو برمی‌گردونه تا OrderService بتونه در درخواست‌های ProductService استفاده کنه.
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        private string? _accessToken;
        private DateTime _expiresAt;
        private readonly SemaphoreSlim _semaphore = new(1, 1);//age 5ta darkhast hamzaman omadan faqat 1 token bgiran

        public ServiceTokenProvider(HttpClient httpClient,IConfiguration configuration)
        {
            _httpClient = httpClient;//برای ارسال درخواست به Keycloak.
            _configuration = configuration;
        }

        public async Task<string> GetTokenAsync()
        {
            if (!string.IsNullOrEmpty(_accessToken) &&
                DateTime.UtcNow < _expiresAt)
            {
                return _accessToken;
            }

            await _semaphore.WaitAsync();
            //فرض کن درخواست اول وارد بخش دریافت توکن شده و درخواست‌های دوم تا پنجم منتظر موندن.
            //وقتی درخواست اول توکن رو گرفت، درخواست دوم وارد می‌شه.
            //اما قبل از دریافت توکن جدید دوباره بررسی می‌کنه:

            try
            {
                // Double Check
                if (!string.IsNullOrEmpty(_accessToken) &&
                    DateTime.UtcNow < _expiresAt)
                {
                    return _accessToken;
                }

                var tokenEndpoint = _configuration["Keycloak:TokenEndpoint"];
                var clientId = _configuration["Keycloak:ClientId"];
                var clientSecret = _configuration["Keycloak:ClientSecret"];

                var parameters = new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = clientId!,
                    ["client_secret"] = clientSecret!
                };

                var response = await _httpClient.PostAsync(
                tokenEndpoint,
                new FormUrlEncodedContent(parameters));

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();

                    throw new HttpRequestException(
                        $"Keycloak token request failed. " +
                        $"Status: {(int)response.StatusCode}, " +
                        $"Response: {error}");
                }

                var content = await response.Content.ReadAsStringAsync();

                using var document = JsonDocument.Parse(content);

                _accessToken = document.RootElement
                    .GetProperty("access_token")
                    .GetString();

                var expiresIn = document.RootElement
                    .GetProperty("expires_in")
                    .GetInt32();

                _expiresAt = DateTime.UtcNow.AddSeconds(expiresIn - 30);

                Console.WriteLine("New Keycloak token received!");

                return _accessToken!;
            }
            finally
            {
                _semaphore.Release();
            }
        }
    }
}
