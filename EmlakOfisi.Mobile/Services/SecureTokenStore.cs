namespace EmlakOfisi.Mobile.Services;

// Android Keystore ile şifrelenmiş alan. Şifre hiçbir zaman saklanmaz.
public class SecureTokenStore : ITokenStore
{
    private const string Key = "refresh_token";

    public async Task<string?> GetAsync()
    {
        try
        {
            return await SecureStorage.Default.GetAsync(Key);
        }
        catch (Exception)
        {
            // Telefonun anahtarı değiştiyse kayıt çözülemez: silinip yeniden giriş istenir
            SecureStorage.Default.RemoveAll();
            return null;
        }
    }

    public Task SetAsync(string refreshToken) => SecureStorage.Default.SetAsync(Key, refreshToken);

    public void Clear()
    {
        try
        {
            SecureStorage.Default.Remove(Key);
        }
        catch (Exception)
        {
            SecureStorage.Default.RemoveAll();   // bu da olmazsa hata çıkış ekranında gösterilir
        }
    }
}
