using EmlakOfisi.WebUI.Extensions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace EmlakOfisi.Tests;

// Yayın hazırlığı: oturum anahtarları klasörde saklanır, uygulama yeniden başlayınca oturumlar düşmez
public class DataProtectionTests
{
    private static IDataProtector NewApp(string keysRoot) =>
        new ServiceCollection().AddLogging().AddPersistentKeys(keysRoot)
            .BuildServiceProvider().GetRequiredService<IDataProtectionProvider>().CreateProtector("oturum");

    [Fact]
    public void Keys_SurviveRestart_ButNotAnotherFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "emlakofisi-keys-" + Guid.NewGuid().ToString("N"));
        var other = root + "-baska";
        try
        {
            var protectedText = NewApp(root).Protect("deneme");

            Assert.NotEmpty(Directory.GetFiles(root, "key-*.xml"));
            Assert.Equal("deneme", NewApp(root).Unprotect(protectedText));   // yeniden başlatma
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => NewApp(other).Unprotect(protectedText));
        }
        finally
        {
            foreach (var dir in new[] { root, other })
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
