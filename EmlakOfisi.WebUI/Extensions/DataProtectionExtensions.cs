using Microsoft.AspNetCore.DataProtection;

namespace EmlakOfisi.WebUI.Extensions
{
    public static class DataProtectionExtensions
    {
        // Web çerezlerini ve mobil token'ları koruyan anahtarlar kalıcı klasörde saklanır. Paylaşımlı hostingde
        // varsayılan yer kalıcı olmayabilir; o zaman her yeniden başlatmada herkesin oturumu düşer.
        // Uygulama adı sabit: site klasörü değişse de anahtarlar geçerli kalır.
        public static IServiceCollection AddPersistentKeys(this IServiceCollection services, string keysRoot)
        {
            services.AddDataProtection()
                .SetApplicationName("EmlakOfisi")
                .PersistKeysToFileSystem(new DirectoryInfo(keysRoot));
            return services;
        }
    }
}
