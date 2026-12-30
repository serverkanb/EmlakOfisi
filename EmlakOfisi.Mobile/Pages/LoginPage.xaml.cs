using EmlakOfisi.Mobile.Services;

namespace EmlakOfisi.Mobile.Pages;

public partial class LoginPage : ContentPage
{
    private readonly ApiClient _api;
    private bool _busy;

    public LoginPage(ApiClient api)
    {
        InitializeComponent();
        _api = api;
        SemanticProperties.SetDescription(Logo, AppInfo.Current.Name);
    }

    public void ShowMessage(string? text)
    {
        Message.Text = text;
        Message.IsVisible = !string.IsNullOrEmpty(text);
    }

    private void OnUserNameCompleted(object? sender, EventArgs e) => Password.Focus();

    private async void OnLogin(object? sender, EventArgs e)
    {
        if (_busy) return;

        var userName = UserName.Text?.Trim() ?? "";
        var password = Password.Text ?? "";
        if (userName.Length == 0 || password.Length == 0)
        {
            ShowMessage("Kullanıcı adı ve şifre girin.");
            return;
        }

        SetBusy(true);
        ShowMessage(null);
        try
        {
            await _api.LoginAsync(userName, password);
            App.ShowContacts(Window);
        }
        catch (ApiException ex)
        {
            Password.Text = "";
            ShowMessage(ex.Message);
        }
        catch (Exception)
        {
            // Ör. telefonun güvenli alanına yazılamadı
            ShowMessage("Giriş tamamlanamadı. Lütfen tekrar deneyin.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        LoginButton.IsEnabled = !busy;
        Busy.IsVisible = Busy.IsRunning = busy;
    }
}
