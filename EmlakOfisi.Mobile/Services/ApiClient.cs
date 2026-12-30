using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace EmlakOfisi.Mobile.Services;

// Yenileme token'ının saklandığı yer (telefonda SecureStorage)
public interface ITokenStore
{
    Task<string?> GetAsync();
    Task SetAsync(string refreshToken);
    void Clear();
}

// Message kullanıcıya gösterilecek Türkçe metindir
public class ApiException(string message) : Exception(message);

// Oturum bitti (süre, pasif hesap, rol/şifre değişikliği): giriş sayfasına dönülür
public class SessionExpiredException(string message) : ApiException(message);

// Sunucuyla konuşan tek yer. Erişim token'ı sadece bellekte durur, yenileme token'ı ITokenStore'da.
public class ApiClient(HttpClient http, ITokenStore store)
{
    private const string ExpiredMessage = "Oturumunuz sona erdi. Lütfen tekrar giriş yapın.";

    private readonly SemaphoreSlim _sessionLock = new(1, 1);
    private string? _accessToken;

    public async Task<bool> HasSessionAsync() => await store.GetAsync() != null;

    public async Task LoginAsync(string userName, string password)
    {
        await _sessionLock.WaitAsync();
        try
        {
            using var response = await SendAsync(() => Post("api/auth/login", new LoginRequest(userName, password), ApiJson.Default.LoginRequest), default);
            if (!response.IsSuccessStatusCode)
                throw new ApiException(await ErrorMessageAsync(response));
            await SaveAsync(response);
        }
        finally
        {
            _sessionLock.Release();
        }
    }

    // Kilit, o sırada süren bir yenilemenin çıkıştan SONRA token'ı geri yazmasını önler
    public async Task LogoutAsync()
    {
        await _sessionLock.WaitAsync();
        try
        {
            ClearSession();
        }
        finally
        {
            _sessionLock.Release();
        }
    }

    public Task<ContactPage> GetContactsAsync(string? search, int? role, int page, CancellationToken token = default)
    {
        var url = $"api/contacts?page={page}";
        if (!string.IsNullOrWhiteSpace(search)) url += "&q=" + Uri.EscapeDataString(search.Trim());
        if (role != null) url += "&role=" + role;
        return GetAsync(url, ApiJson.Default.ContactPage, token);
    }

    private async Task<T> GetAsync<T>(string url, JsonTypeInfo<T> type, CancellationToken token)
    {
        var accessToken = _accessToken ?? await RefreshAsync(null, token);
        var response = await SendAsync(() => Get(url, accessToken), token);
        try
        {
            // Erişim token'ı 5 dakikalıktır: 401 gelirse bir kez yenilenip istek tekrarlanır
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                accessToken = await RefreshAsync(accessToken, token);
                response.Dispose();
                response = await SendAsync(() => Get(url, accessToken), token);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    await LogoutAsync();
                    throw new SessionExpiredException(ExpiredMessage);
                }
            }

            if (!response.IsSuccessStatusCode)
                throw new ApiException(await ErrorMessageAsync(response));
            return await ReadAsync(response, type, token);
        }
        finally
        {
            response.Dispose();
        }
    }

    // Aynı anda gelen istekler tek yenileme yapar: beklerken başka istek yenilediyse onun token'ı kullanılır
    private async Task<string> RefreshAsync(string? usedToken, CancellationToken token)
    {
        await _sessionLock.WaitAsync(token);
        try
        {
            if (_accessToken != null && _accessToken != usedToken)
                return _accessToken;

            var refreshToken = await store.GetAsync() ?? throw new SessionExpiredException(ExpiredMessage);
            // Arama değişince iptal edilen istek, yeni token alınırken yarıda kalmasın diye token verilmez
            using var response = await SendAsync(() => Post("api/auth/refresh", new RefreshRequest(refreshToken), ApiJson.Default.RefreshRequest), default);

            // Sadece sunucu "geçersiz" derse oturum silinir; bağlantı ya da sunucu hatasında korunur
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                var message = await ErrorMessageAsync(response);
                ClearSession();
                throw new SessionExpiredException(message);
            }
            if (!response.IsSuccessStatusCode)
                throw new ApiException(await ErrorMessageAsync(response));

            return await SaveAsync(response);
        }
        finally
        {
            _sessionLock.Release();
        }
    }

    private async Task<string> SaveAsync(HttpResponseMessage response)
    {
        var tokens = await ReadAsync(response, ApiJson.Default.TokenResponse, default);
        await store.SetAsync(tokens.RefreshToken);
        return _accessToken = tokens.AccessToken;
    }

    private void ClearSession()
    {
        _accessToken = null;
        store.Clear();
    }

    private static HttpRequestMessage Get(string url, string accessToken) =>
        new(HttpMethod.Get, url) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", accessToken) } };

    private static HttpRequestMessage Post<T>(string url, T body, JsonTypeInfo<T> type) =>
        new(HttpMethod.Post, url) { Content = JsonContent.Create(body, type) };

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> create, CancellationToken token)
    {
        try
        {
            using var request = create();
            return await http.SendAsync(request, token);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or WebException || (ex is OperationCanceledException && !token.IsCancellationRequested))
        {
            throw new ApiException("Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.");
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> type, CancellationToken token)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(type, token) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new ApiException("Sunucudan beklenmeyen bir yanıt geldi.");
        }
    }

    // Sunucunun { code, message } mesajı varsa o; gövdesiz ya da farklı biçimli yanıtta duruma göre Türkçe metin
    private static async Task<string> ErrorMessageAsync(HttpResponseMessage response)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync(ApiJson.Default.ErrorResponse);
            if (!string.IsNullOrWhiteSpace(error?.Message))
                return error.Message;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
        }

        return response.StatusCode switch
        {
            HttpStatusCode.BadRequest => "Girilen bilgileri kontrol edin.",
            HttpStatusCode.Unauthorized => ExpiredMessage,
            HttpStatusCode.Forbidden => "Bu işlem için yetkiniz yok.",
            HttpStatusCode.NotFound => "Kayıt bulunamadı.",
            _ => "Sunucuda bir hata oluştu. Lütfen biraz sonra tekrar deneyin."
        };
    }
}
