using System.Security.Claims;
using EmlakOfisi.BusinessLayer.Concrete;
using EmlakOfisi.DataAccessLayer.Concrete;
using EmlakOfisi.EntityLayer.Constants;
using EmlakOfisi.EntityLayer.Entities;
using EmlakOfisi.EntityLayer.Enums;
using EmlakOfisi.WebUI.Controllers.Api;
using EmlakOfisi.WebUI.Extensions;
using EmlakOfisi.WebUI.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EmlakOfisi.Tests;

// Mobil API: giriş, token yenileme ve müşteri listesi.
// Token'sız istekte 401 ve çerezin kabul edilmemesi çalışan uygulamada denenir (HTTP hattı gerekir);
// kural olarak AuthorizationRulesTests'te de sabitlenmiştir.
public class ApiTests
{
    private const string Password = "TestSifre123";

    private static IOptionsMonitor<BearerTokenOptions> CreateBearerOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddAuthentication().AddBearerToken(AuthApiController.BearerScheme);
        return services.BuildServiceProvider().GetRequiredService<IOptionsMonitor<BearerTokenOptions>>();
    }

    private static AuthApiController Auth(TestIdentity identity, IOptionsMonitor<BearerTokenOptions>? options = null) =>
        new(identity.SignInManager, identity.UserManager, options ?? CreateBearerOptions());

    private static async Task<string> RefreshTokenAsync(TestIdentity identity, IOptionsMonitor<BearerTokenOptions> options,
        AppUser user, DateTimeOffset expires)
    {
        var principal = await identity.SignInManager.CreateUserPrincipalAsync(user);
        var ticket = new AuthenticationTicket(principal, new AuthenticationProperties { ExpiresUtc = expires },
            $"{AuthApiController.BearerScheme}:RefreshToken");
        return options.Get(AuthApiController.BearerScheme).RefreshTokenProtector.Protect(ticket);
    }

    private static void AssertError(IActionResult result, int status, string code)
    {
        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(status, error.StatusCode);
        Assert.Equal(code, Assert.IsType<ApiError>(error.Value).Code);
    }

    private static ClaimsPrincipal AssertSignedIn(IActionResult result)
    {
        var signIn = Assert.IsType<SignInResult>(result);
        Assert.Equal(AuthApiController.BearerScheme, signIn.AuthenticationScheme); // web çerezi yazılmaz
        return signIn.Principal;
    }

    [Fact]
    public async Task Login_ValidUser_IssuesTokenWithIdAndRole()
    {
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);

        var principal = AssertSignedIn(await Auth(identity).Login(new ApiLoginRequest { UserName = "ayse", Password = Password }));

        Assert.Equal(user.Id, principal.GetUserId());
        Assert.True(principal.IsInRole(RoleNames.Agent));
        Assert.False(principal.CanSeeAll());
    }

    [Fact]
    public async Task Login_UnknownUserAndWrongPassword_GiveSameError()
    {
        using var identity = await TestIdentity.CreateAsync();
        await identity.AddUserAsync("ayse", RoleNames.Agent);
        var auth = Auth(identity);

        AssertError(await auth.Login(new ApiLoginRequest { UserName = "yok", Password = Password }), 401, "invalid_credentials");
        AssertError(await auth.Login(new ApiLoginRequest { UserName = "ayse", Password = "yanlis1234" }), 401, "invalid_credentials");
    }

    [Fact]
    public async Task Login_FiveWrongAttempts_LocksAccount_EvenForCorrectPassword()
    {
        using var identity = await TestIdentity.CreateAsync();
        await identity.AddUserAsync("ayse", RoleNames.Agent);
        var auth = Auth(identity);

        for (var i = 0; i < 5; i++)
            await auth.Login(new ApiLoginRequest { UserName = "ayse", Password = "yanlis1234" });

        AssertError(await auth.Login(new ApiLoginRequest { UserName = "ayse", Password = Password }), 423, "locked_out");
    }

    [Fact]
    public async Task Login_InactiveUser_IsRejected_AndStatusIsHiddenWithoutPassword()
    {
        using var identity = await TestIdentity.CreateAsync();
        await identity.AddUserAsync("ayse", RoleNames.Agent, isActive: false);
        var auth = Auth(identity);

        AssertError(await auth.Login(new ApiLoginRequest { UserName = "ayse", Password = Password }), 403, "inactive");
        AssertError(await auth.Login(new ApiLoginRequest { UserName = "ayse", Password = "yanlis1234" }), 401, "invalid_credentials");
    }

    [Fact]
    public async Task Login_MustChangePassword_IsRejected()
    {
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);
        user.MustChangePassword = true;
        await identity.UserManager.UpdateAsync(user);

        AssertError(await Auth(identity).Login(new ApiLoginRequest { UserName = "ayse", Password = Password }), 403, "must_change_password");
    }

    [Fact]
    public async Task Refresh_ValidToken_IssuesNewToken()
    {
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var options = CreateBearerOptions();
        var token = await RefreshTokenAsync(identity, options, user, DateTimeOffset.UtcNow.AddDays(1));

        var principal = AssertSignedIn(await Auth(identity, options).Refresh(new ApiRefreshRequest { RefreshToken = token }));

        Assert.Equal(user.Id, principal.GetUserId());
    }

    [Fact]
    public async Task Refresh_ExpiredOrInvalidToken_IsRejected()
    {
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var options = CreateBearerOptions();
        var auth = Auth(identity, options);
        var expired = await RefreshTokenAsync(identity, options, user, DateTimeOffset.UtcNow.AddMinutes(-1));

        AssertError(await auth.Refresh(new ApiRefreshRequest { RefreshToken = expired }), 401, "invalid_refresh_token");
        AssertError(await auth.Refresh(new ApiRefreshRequest { RefreshToken = "uydurma" }), 401, "invalid_refresh_token");
    }

    [Fact]
    public async Task Refresh_AfterSecurityStampChange_IsRejected()
    {
        // Rol değişikliği, pasif yapma ve şifre değiştirme stamp'i yeniler
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var options = CreateBearerOptions();
        var token = await RefreshTokenAsync(identity, options, user, DateTimeOffset.UtcNow.AddDays(1));

        await identity.UserManager.UpdateSecurityStampAsync(user);

        AssertError(await Auth(identity, options).Refresh(new ApiRefreshRequest { RefreshToken = token }), 401, "invalid_refresh_token");
    }

    [Fact]
    public async Task Refresh_InactiveUser_IsRejected_EvenIfStampIsSame()
    {
        using var identity = await TestIdentity.CreateAsync();
        var user = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var options = CreateBearerOptions();
        var token = await RefreshTokenAsync(identity, options, user, DateTimeOffset.UtcNow.AddDays(1));

        user.IsActive = false;
        await identity.UserManager.UpdateAsync(user);

        AssertError(await Auth(identity, options).Refresh(new ApiRefreshRequest { RefreshToken = token }), 403, "inactive");
    }

    private static ContactApiController Contacts(TestIdentity identity, AppUser user, string role) =>
        new(new ContactManager(new EfContactDal(identity.Db)))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                        new Claim(ClaimTypes.Role, role)
                    }, "Test"))
                }
            }
        };

    private static void AddContact(TestIdentity identity, AppUser owner, string name, Visibility visibility, string phone = "0100 000 00 01") =>
        new ContactManager(new EfContactDal(identity.Db)).TCreate(
            new Contact { Name = name, Surname = "Test", Phone = phone, Visibility = visibility, IsBuyer = true }, owner.Id);

    [Fact]
    public async Task Contacts_Agent_DoesNotSeeOthersPrivate_EvenInSearchAndCount()
    {
        using var identity = await TestIdentity.CreateAsync();
        var ayse = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var bora = await identity.AddUserAsync("bora", RoleNames.Agent);
        AddContact(identity, ayse, "AyseGizli", Visibility.OnlyMe);
        AddContact(identity, bora, "BoraAcik", Visibility.Public);
        AddContact(identity, bora, "BoraGizli", Visibility.OnlyMe, "0100 123 45 67");
        var api = Contacts(identity, ayse, RoleNames.Agent);

        var all = api.List(null, null).Value!;

        Assert.Equal(new[] { "AyseGizli Test", "BoraAcik Test" }, all.Items.Select(i => i.FullName).OrderBy(n => n));
        Assert.Equal(2, all.TotalCount);
        Assert.True(all.Items.Single(i => i.FullName == "AyseGizli Test").IsMine);
        Assert.Equal(0, api.List("BoraGizli", null).Value!.TotalCount);
        Assert.Equal(0, api.List("123 45 67", null).Value!.TotalCount);
    }

    [Fact]
    public async Task Contacts_Manager_SeesAll()
    {
        using var identity = await TestIdentity.CreateAsync();
        var ayse = await identity.AddUserAsync("ayse", RoleNames.Agent);
        var mert = await identity.AddUserAsync("mert", RoleNames.Manager);
        AddContact(identity, ayse, "AyseGizli", Visibility.OnlyMe);

        Assert.Equal(1, Contacts(identity, mert, RoleNames.Manager).List(null, null).Value!.TotalCount);
    }

    [Fact]
    public async Task Contacts_RoleFilter_Paging_AndDialNumber()
    {
        using var identity = await TestIdentity.CreateAsync();
        var ayse = await identity.AddUserAsync("ayse", RoleNames.Agent);
        for (var i = 0; i < ContactApiController.PageSize + 1; i++)
            AddContact(identity, ayse, $"Kisi{i:00}", Visibility.OnlyMe);
        var api = Contacts(identity, ayse, RoleNames.Agent);

        var first = api.List(null, ContactRole.Buyer, 0).Value!;
        Assert.Equal(1, first.Page);
        Assert.Equal(ContactApiController.PageSize, first.Items.Count);
        Assert.Equal(ContactApiController.PageSize + 1, first.TotalCount);
        Assert.All(first.Items, i => Assert.Equal("901000000001", i.DialNumber));

        Assert.Single(api.List(null, null, 2).Value!.Items);
        Assert.Empty(api.List(null, null, 3).Value!.Items);
        Assert.Equal(0, api.List(null, ContactRole.Seller).Value!.TotalCount);
    }

    [Fact]
    public void ContactItem_DoesNotExposeNotesOrEmail()
    {
        var names = typeof(ApiContactItem).GetProperties().Select(p => p.Name).ToList();

        Assert.DoesNotContain("Notes", names);
        Assert.DoesNotContain("Email", names);
        Assert.DoesNotContain("CreatedByUserId", names);
    }
}
