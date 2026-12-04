using System.Net.Http.Headers;

namespace OrderService.Services
{
    public class ServiceTokenHandler : DelegatingHandler
    {
        //kar in class
        //از Keycloak توکن می‌گیرد؛ البته اگر توکن قبلی هنوز معتبر باشد، همان را برمی‌گرداند.
        //توکن رو در Header درخواست قرار می‌ده.
        //درخواست رو به مرحله بعدی زنجیره Handlerها و در نهایت ProductService می‌فرسته.
        private readonly IServiceTokenProvider _tokenProvider;

        public ServiceTokenHandler(IServiceTokenProvider tokenProvider)
        {
            _tokenProvider = tokenProvider;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var token = await _tokenProvider.GetTokenAsync();

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
