using System.ComponentModel.DataAnnotations;
using EmlakOfisi.EntityLayer.Enums;

namespace EmlakOfisi.WebUI.Models
{
    // Mobil uygulamanın kullandığı istek/yanıt modelleri. Entity'ler API'den doğrudan DÖNDÜRÜLMEZ.
    public class ApiLoginRequest
    {
        [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
        public string UserName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        public string Password { get; set; } = string.Empty;
    }

    public class ApiRefreshRequest
    {
        [Required(ErrorMessage = "Yenileme token'ı zorunludur.")]
        public string RefreshToken { get; set; } = string.Empty;
    }

    // Code: uygulamanın ayırt etmesi için sabit değer, Message: kullanıcıya gösterilecek Türkçe metin
    public record ApiError(string Code, string Message);

    // Liste satırı. Not ve e-posta bilerek yok.
    public class ApiContactItem
    {
        public int ContactId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? DialNumber { get; set; }   // 905321112233 (Ara ve WhatsApp için); numara geçersizse null
        public bool IsBuyer { get; set; }
        public bool IsSeller { get; set; }
        public bool IsTenant { get; set; }
        public bool IsLandlord { get; set; }
        public Visibility Visibility { get; set; }
        public bool IsMine { get; set; }
    }

    public class ApiPagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
    }
}
