namespace OrderService.Services
{
    public interface IServiceTokenProvider
    {
        Task<string> GetTokenAsync();
    }
}
