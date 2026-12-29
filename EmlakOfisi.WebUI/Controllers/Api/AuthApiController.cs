using EmlakOfisi.EntityLayer.Entities;
using EmlakOfisi.WebUI.Models;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EmlakOfisi.WebUI.Controllers.Api
{
    // Mobil uygulama girişi. Kurallar web girişiyle (LoginController) aynıdır: önce şifre ve kilit, sonra aktiflik.
    // Çerez yazılmaz; yanıt erişim ve yenileme token'ıdır (süreleri Program.cs'te).
    // Antiforgery gerekmez: çerez kullanılmadığı için başka bir site kullanıcı adına istek gönderemez.
    [ApiController]
    [Route("api/auth")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class AuthApiController : ControllerBase
    {
        public const string BearerScheme = "MobileBearer";

        private readonly SignInManager<AppUser> _signInManager;
        private readonly UserManager<AppUser> _userManager;
        private readonly IOptionsMonitor<BearerTokenOptions> _bearerOptions;

        public AuthApiController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager,
            IOptionsMonitor<BearerTokenOptions> bearerOptions)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _bearerOptions = bearerOptions;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(ApiLoginRequest request)
        {
            var user = await _userManager.FindByNameAsync(request.UserName);
            if (user != null)
            {
                var check = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

                if (check.IsLockedOut)
                    return Error(StatusCodes.Status423Locked, "locked_out",
                        "Çok sayıda hatalı deneme yapıldı. Lütfen 15 dakika sonra tekrar deneyin.");

                if (check.Succeeded)
                    return await IssueTokensAsync(user);
            }

            return Error(StatusCodes.Status401Unauthorized, "invalid_credentials", "Kullanıcı adı veya şifre yanlış.");
        }

        // Rol değişikliği, pasif yapma ve şifre değiştirme security stamp'i yeniler; eski yenileme token'ı geçersiz kalır.
        // Yeni token kullanıcının veritabanındaki güncel rol ve izinleriyle üretilir.
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(ApiRefreshRequest request)
        {
            var ticket = _bearerOptions.Get(BearerScheme).RefreshTokenProtector.Unprotect(request.RefreshToken);

            if (ticket?.Properties.ExpiresUtc is { } expiresUtc && DateTimeOffset.UtcNow < expiresUtc)
            {
                var user = await _signInManager.ValidateSecurityStampAsync(ticket.Principal);
                if (user != null)
                    return await IssueTokensAsync(user);
            }

            return Error(StatusCodes.Status401Unauthorized, "invalid_refresh_token", "Oturumunuz sona erdi. Lütfen tekrar giriş yapın.");
        }

        private async Task<IActionResult> IssueTokensAsync(AppUser user)
        {
            if (!user.IsActive)
                return Error(StatusCodes.Status403Forbidden, "inactive",
                    "Hesabınız pasif durumda. Lütfen yöneticiyle iletişime geçin.");

            if (user.MustChangePassword)
                return Error(StatusCodes.Status403Forbidden, "must_change_password",
                    "İlk girişte şifrenizi değiştirmeniz gerekiyor. Lütfen önce web sitesinden giriş yapıp şifrenizi değiştirin.");

            return SignIn(await _signInManager.CreateUserPrincipalAsync(user), BearerScheme);
        }

        private ObjectResult Error(int status, string code, string message) => StatusCode(status, new ApiError(code, message));
    }
}
