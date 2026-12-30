using System.Text.Json.Serialization;

namespace EmlakOfisi.Mobile.Services;

// Sunucudaki Models/ApiModels.cs karşılıkları (JSON alan adları aynı olmalı).
// Bu klasördeki SecureTokenStore dışındaki dosyalar MAUI kullanmaz; EmlakOfisi.Tests aynı dosyaları derleyip test eder.
public record LoginRequest(string UserName, string Password);
public record RefreshRequest(string RefreshToken);
public record TokenResponse(string AccessToken, string RefreshToken);
public record ErrorResponse(string? Code, string? Message);
public record ContactPage(List<ContactItem> Items, int Page, int PageSize, int TotalCount);

public record ContactItem
{
    public int ContactId { get; init; }
    public string FullName { get; init; } = "";
    public string Phone { get; init; } = "";
    public bool IsBuyer { get; init; }
    public bool IsSeller { get; init; }
    public bool IsTenant { get; init; }
    public bool IsLandlord { get; init; }
    public int Visibility { get; init; }   // 0 = Sadece Ben, 1 = Herkese Açık
    public bool IsMine { get; init; }

    [JsonIgnore] public bool IsPrivate => Visibility == 0;

    [JsonIgnore]
    public string RolesText => string.Join(" · ", new[]
    {
        IsBuyer ? "Alıcı" : null, IsSeller ? "Satıcı" : null,
        IsTenant ? "Kiracı" : null, IsLandlord ? "Mülk sahibi" : null
    }.Where(r => r != null));
}

// Yayın sürümünde kullanılmayan kod atıldığı için JSON dönüşümü derleme sırasında üretilir
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(RefreshRequest))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(ErrorResponse))]
[JsonSerializable(typeof(ContactPage))]
public partial class ApiJson : JsonSerializerContext;
