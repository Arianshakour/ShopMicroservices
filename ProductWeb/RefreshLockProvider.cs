using System.Collections.Concurrent;

namespace ProductWeb
{
    public class RefreshLockProvider
    {
        //ConcurrentDictionary یک دیکشنری امن برای دسترسی هم‌زمان چند درخواست است.
        //کلید دیکشنری شناسه نشست کاربر خواهد بود.
        //GetOrAdd اگر برای آن نشست قفلی وجود نداشته باشد، می‌سازد؛ در غیر این صورت همان قفل قبلی را برمی‌گرداند.
        //SemaphoreSlim(1, 1) یعنی در هر لحظه فقط یک درخواست می‌تواند وارد بخش محافظت‌شده شود.
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        private readonly ConcurrentDictionary<string, RefreshedTokens> _tokens = new();

        public SemaphoreSlim GetLock(string key)
        {
            return _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        }



        //GetLock: قفل مخصوص هر نشست را می‌دهد.
        //GetTokens و SetTokens: توکن‌های جدید را بین درخواست‌های هم‌زمان به اشتراک می‌گذارند.
        //درخواست اول توکن جدید را دریافت می‌کند و با SetTokens ذخیره می‌کند. درخواست دوم بعد از ورود به قفل، با GetTokens توکن جدید را می‌خواند و دیگر Refresh تکراری انجام نمی‌دهد.
        public RefreshedTokens? GetTokens(string key)
        {
            _tokens.TryGetValue(key, out var tokens);

            return tokens;
        }

        public void SetTokens(string key, RefreshedTokens tokens)
        {
            _tokens[key] = tokens;
        }
    }

    public record RefreshedTokens(
        string AccessToken,
        string RefreshToken,
        DateTimeOffset ExpiresAt
    );
}
