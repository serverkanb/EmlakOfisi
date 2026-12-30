using System.Net;
using System.Text;
using System.Text.Json;
using EmlakOfisi.Mobile.Services;
using EmlakOfisi.WebUI.Extensions;
using EmlakOfisi.WebUI.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EmlakOfisi.Tests;

// Mobil uygulamanın sunucuyla konuşan kodu (sahte sunucuyla): token yenileme, oturum bitişi, hata mesajları.
public class MobileApiClientTests
{
    private const string Page = """{"items":[{"contactId":1,"fullName":"Ali Işık","phone":"0100","isBuyer":true,"isTenant":true,"visibility":0,"isMine":true}],"page":1,"pageSize":20,"totalCount":1}""";

    private sealed class FakeStore(string? token) : ITokenStore
    {
        public string? Token { get; private set; } = token;
        public Task<string?> GetAsync() => Task.FromResult(Token);
        public Task SetAsync(string refreshToken) { Token = refreshToken; return Task.CompletedTask; }
        public void Clear() => Token = null;
    }

    private sealed class FakeServer(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle) : HttpMessageHandler
    {
        public List<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            lock (Requests) Requests.Add($"{request.RequestUri!.PathAndQuery} {request.Headers.Authorization?.Parameter}".Trim());
            return handle(request);
        }
    }

    private static HttpResponseMessage Json(string body, int status = 200) =>
        new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Tokens(int n) => Json($$"""{"tokenType":"Bearer","accessToken":"A{{n}}","expiresIn":300,"refreshToken":"R{{n}}"}""");

    private static bool IsRefresh(HttpRequestMessage r) => r.RequestUri!.AbsolutePath == "/api/auth/refresh";

    private static (ApiClient Api, FakeServer Server, FakeStore Store) Create(Func<HttpRequestMessage, HttpResponseMessage> handle,
        string? refreshToken = "R0") => CreateAsync(r => Task.FromResult(handle(r)), refreshToken);

    private static (ApiClient Api, FakeServer Server, FakeStore Store) CreateAsync(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle,
        string? refreshToken = "R0")
    {
        var server = new FakeServer(handle);
        var store = new FakeStore(refreshToken);
        return (new ApiClient(new HttpClient(server) { BaseAddress = new Uri("http://localhost/") }, store), server, store);
    }

    [Fact]
    public async Task Login_StoresOnlyRefreshToken_AndUsesAccessToken()
    {
        var (api, server, store) = Create(r => r.Method == HttpMethod.Post ? Tokens(1) : Json(Page), refreshToken: null);
        Assert.False(await api.HasSessionAsync());

        await api.LoginAsync("ayse", "TestSifre123");
        var page = await api.GetContactsAsync(null, null, 1);

        Assert.Equal("R1", store.Token);
        Assert.Equal(new[] { "/api/auth/login", "/api/contacts?page=1 A1" }, server.Requests);
        var item = Assert.Single(page.Items);
        Assert.Equal("Ali Işık", item.FullName);
        Assert.Equal("Alıcı · Kiracı", item.RolesText);
        Assert.True(item.IsPrivate);
    }

    [Fact]
    public async Task Login_Rejected_ShowsServerMessage_AndStoresNothing()
    {
        var (api, _, store) = Create(_ => Json("""{"code":"inactive","message":"Hesabınız pasif durumda."}""", 403), refreshToken: null);

        var ex = await Assert.ThrowsAsync<ApiException>(() => api.LoginAsync("ayse", "x"));

        Assert.Equal("Hesabınız pasif durumda.", ex.Message);
        Assert.Null(store.Token);
    }

    [Fact]
    public async Task Contacts_EscapesSearch_AndSendsFilter()
    {
        var (api, server, _) = Create(r => IsRefresh(r) ? Tokens(1) : Json(Page));

        await api.GetContactsAsync(" ışık & a=b ", 2, 3);

        Assert.Equal("/api/contacts?page=3&q=%C4%B1%C5%9F%C4%B1k%20%26%20a%3Db&role=2 A1", server.Requests[^1]);
    }

    [Fact]
    public async Task ExpiredAccessToken_IsRefreshedOnce_AndRequestRepeated()
    {
        var refreshes = 0;
        var (api, server, store) = Create(r => IsRefresh(r) ? Tokens(++refreshes)
            : r.Headers.Authorization!.Parameter == "A1" ? new HttpResponseMessage(HttpStatusCode.Unauthorized) : Json(Page));

        await api.GetContactsAsync(null, null, 1);

        Assert.Equal(2, refreshes); // açılışta bir, süresi dolunca bir
        Assert.Equal("R2", store.Token);
        Assert.EndsWith("A2", server.Requests[^1]);
    }

    [Fact]
    public async Task ParallelRequests_ShareSingleRefresh()
    {
        var refreshes = 0;
        var (api, _, _) = CreateAsync(async r =>
        {
            if (!IsRefresh(r)) return Json(Page);
            var n = Interlocked.Increment(ref refreshes);
            await Task.Delay(50);
            return Tokens(n);
        });

        await Task.WhenAll(Enumerable.Range(1, 5).Select(i => api.GetContactsAsync(null, null, i)));

        Assert.Equal(1, refreshes);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task RefreshRejected_EndsSession(int status)
    {
        var (api, _, store) = Create(_ => new HttpResponseMessage((HttpStatusCode)status));

        await Assert.ThrowsAsync<SessionExpiredException>(() => api.GetContactsAsync(null, null, 1));

        Assert.Null(store.Token);
    }

    [Fact]
    public async Task ServerErrorOrNoConnection_KeepsSession()
    {
        var (api, _, store) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Assert.IsNotType<SessionExpiredException>(await Assert.ThrowsAnyAsync<ApiException>(() => api.GetContactsAsync(null, null, 1)));
        Assert.Equal("R0", store.Token);

        (api, _, store) = Create(_ => throw new HttpRequestException("yok"));
        var ex = await Assert.ThrowsAnyAsync<ApiException>(() => api.GetContactsAsync(null, null, 1));
        Assert.StartsWith("Sunucuya ulaşılamadı", ex.Message);
        Assert.Equal("R0", store.Token);
    }

    [Fact]
    public async Task Logout_DuringRefresh_DoesNotBringSessionBack()
    {
        var started = new TaskCompletionSource();
        var finish = new TaskCompletionSource();
        var (api, _, store) = CreateAsync(async r =>
        {
            if (!IsRefresh(r)) return Json(Page);
            started.SetResult();
            await finish.Task;
            return Tokens(1);
        });

        var request = api.GetContactsAsync(null, null, 1);
        await started.Task;
        var logout = api.LogoutAsync();
        finish.SetResult();
        await Task.WhenAll(request, logout);

        Assert.Null(store.Token);
        await Assert.ThrowsAsync<SessionExpiredException>(() => api.GetContactsAsync(null, null, 1));
    }

    [Fact]
    public async Task ErrorWithoutBody_ValidationProblem_AndHtml_GiveTurkishMessage()
    {
        async Task<string> MessageFor(HttpResponseMessage response)
        {
            var (api, _, _) = Create(r => IsRefresh(r) ? Tokens(1) : response);
            return (await Assert.ThrowsAsync<ApiException>(() => api.GetContactsAsync(null, null, 1))).Message;
        }

        Assert.Equal("Bu işlem için yetkiniz yok.", await MessageFor(new HttpResponseMessage(HttpStatusCode.Forbidden)));
        Assert.Equal("Girilen bilgileri kontrol edin.", await MessageFor(Json("""{"title":"One or more validation errors occurred.","errors":{}}""", 400)));
        Assert.StartsWith("Sunucuda bir hata", await MessageFor(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>", Encoding.UTF8, "text/html") }));
        Assert.StartsWith("Sunucudan beklenmeyen", await MessageFor(Json("<html>")));
    }

    [Fact]
    public void ContactItem_MatchesServerJson()
    {
        // Sunucudaki alan adı değişirse mobil liste sessizce boş kalmasın
        var json = JsonSerializer.Serialize(new ApiPagedResult<ApiContactItem>
        {
            Items = { new ApiContactItem { ContactId = 7, FullName = "Ali", Phone = "0100", IsSeller = true, IsLandlord = true, IsMine = true,
                Visibility = EmlakOfisi.EntityLayer.Enums.Visibility.Public } },
            Page = 2, PageSize = 20, TotalCount = 21
        }, JsonSerializerOptions.Web);

        var page = JsonSerializer.Deserialize(json, ApiJson.Default.ContactPage)!;

        Assert.Equal((2, 20, 21), (page.Page, page.PageSize, page.TotalCount));
        var item = Assert.Single(page.Items);
        Assert.Equal((7, "Ali", "0100", "Satıcı · Mülk sahibi", true, false),
            (item.ContactId, item.FullName, item.Phone, item.RolesText, item.IsMine, item.IsPrivate));
    }

    // Sunucu tarafı: /api altındaki beklenmeyen hata JSON döner, diğer sayfalar etkilenmez
    [Fact]
    public async Task ApiException_ReturnsJson500_WithoutDetails_OnlyUnderApi()
    {
        using var services = new ServiceCollection().AddLogging().AddMetrics()
            .AddSingleton<System.Diagnostics.DiagnosticListener>(new System.Diagnostics.DiagnosticListener("test"))
            .BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseApiJsonErrors();
        app.Run(_ => throw new InvalidOperationException("gizli ayrıntı"));
        var pipeline = app.Build();

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "POST";
        context.Request.Path = "/api/auth/login";
        context.Response.Body = new MemoryStream();
        await pipeline(context);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal(500, context.Response.StatusCode);
        Assert.Equal("server_error", JsonSerializer.Deserialize(body, ApiJson.Default.ErrorResponse)!.Code);
        Assert.DoesNotContain("gizli", body);

        var web = new DefaultHttpContext { RequestServices = services };
        web.Request.Path = "/Contact";
        await Assert.ThrowsAsync<InvalidOperationException>(() => pipeline(web));
    }
}
