using System.Collections.ObjectModel;
using EmlakOfisi.Mobile.Services;

namespace EmlakOfisi.Mobile.Pages;

public partial class ContactsPage : ContentPage
{
    // Sıra sunucudaki ContactRole değerleriyle aynı (1 = Alıcı ... 4 = Mülk sahibi); 0 = filtre yok
    private static readonly string[] Roles = ["Tüm roller", "Alıcı", "Satıcı", "Kiracı", "Mülk sahibi"];

    private readonly ApiClient _api;
    private readonly ObservableCollection<ContactItem> _items = [];
    private CancellationTokenSource _load = new();
    private int _page;
    private bool _hasMore;
    private bool _loadingMore;
    private bool _started;
    private DateTime _loadedAt;

    public ContactsPage(ApiClient api)
    {
        InitializeComponent();
        _api = api;
        List.ItemsSource = _items;
        RolePicker.ItemsSource = Roles;
        RolePicker.SelectedIndex = 0;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_started) return;
        _started = true;
        await ReloadAsync();
    }

    // Uygulama uzun süre arkada kaldıysa liste yenilenir; oturum bittiyse (ör. hesap pasif) eski veri ekranda kalmaz
    public async void OnResumed()
    {
        if (_started && DateTime.UtcNow - _loadedAt > TimeSpan.FromMinutes(5)) await ReloadAsync();
    }

    private async void OnSearchChanged(object? sender, TextChangedEventArgs e) => await ReloadAsync(delay: 400);
    private async void OnSearchPressed(object? sender, EventArgs e) => await ReloadAsync();
    private async void OnRoleChanged(object? sender, EventArgs e) { if (_started) await ReloadAsync(); }
    private async void OnRetry(object? sender, EventArgs e) => await ReloadAsync();
    private async void OnRefreshing(object? sender, EventArgs e) => await ReloadAsync();

    // Listeyi baştan yükler. Önceki yükleme iptal edilir; eski aramanın geç gelen sonucu yenisinin üstüne yazılamaz.
    private async Task ReloadAsync(int delay = 0)
    {
        _load.Cancel();
        var load = _load = new CancellationTokenSource();
        _hasMore = false;   // yeni liste gelene kadar kaydırma, eski sayfa numarasıyla istek göndermesin
        try
        {
            if (delay > 0) await Task.Delay(delay, load.Token);
            EmptyText.Text = "Yükleniyor…";
            var result = await FetchAsync(1, load.Token);
            load.Token.ThrowIfCancellationRequested();

            _items.Clear();
            foreach (var item in result.Items) _items.Add(item);
            SetPage(result);
            _loadedAt = DateTime.UtcNow;
            EmptyText.Text = "Kayıt bulunamadı.";
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!load.IsCancellationRequested)
            {
                EmptyText.Text = "";
                Handle(ex);
            }
        }
        finally
        {
            if (load == _load) Refresh.IsRefreshing = false;
        }
    }

    private async void OnLoadMore(object? sender, EventArgs e)
    {
        if (_loadingMore || !_hasMore) return;
        _loadingMore = true;
        var load = _load;
        try
        {
            var result = await FetchAsync(_page + 1, load.Token);
            load.Token.ThrowIfCancellationRequested();

            // Bu arada kayıt eklendiyse sayfalar kayar; aynı kişi iki kez gösterilmez
            foreach (var item in result.Items.Where(i => _items.All(x => x.ContactId != i.ContactId)))
                _items.Add(item);
            SetPage(result);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!load.IsCancellationRequested) Handle(ex);
        }
        finally
        {
            _loadingMore = false;
        }
    }

    private Task<ContactPage> FetchAsync(int page, CancellationToken token)
    {
        int? role = RolePicker.SelectedIndex > 0 ? RolePicker.SelectedIndex : null;
        return _api.GetContactsAsync(Search.Text, role, page, token);
    }

    private void SetPage(ContactPage result)
    {
        _page = result.Page;
        _hasMore = result.Items.Count > 0 && result.Page * result.PageSize < result.TotalCount;
        Total.Text = $"{result.TotalCount} kayıt";
        ErrorPanel.IsVisible = false;
    }

    // async void içinde yakalanmayan hata uygulamayı kapatır; bu yüzden beklenmeyen hatalar da burada gösterilir
    private void Handle(Exception ex)
    {
        if (ex is SessionExpiredException)
        {
            App.ShowLogin(Window, ex.Message);
            return;
        }
        ErrorText.Text = ex is ApiException ? ex.Message : "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.";
        ErrorPanel.IsVisible = true;
    }

    private async void OnLogout(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Çıkış", "Oturumu kapatmak istiyor musunuz?", "Çıkış yap", "Vazgeç")) return;
        _load.Cancel();
        IsEnabled = false;
        try
        {
            await _api.LogoutAsync();
            App.ShowLogin(Window);
        }
        catch (Exception)
        {
            IsEnabled = true;
            await DisplayAlertAsync("Çıkış", "Çıkış tamamlanamadı. Lütfen tekrar deneyin.", "Tamam");
        }
    }
}
