using EmlakOfisi.Mobile.Pages;
using EmlakOfisi.Mobile.Services;

namespace EmlakOfisi.Mobile;

public partial class App : Application
{
    private readonly ApiClient _api;

    public App(ApiClient api)
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
        _api = api;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new ContentPage());
        // Kayıtlı oturum varsa doğrudan listeye; geçersizse liste ilk istekte girişe döner
        window.Created += async (_, _) =>
        {
            if (await _api.HasSessionAsync()) ShowContacts(window);
            else ShowLogin(window);
        };
        window.Resumed += (_, _) =>
        {
            if ((window.Page as NavigationPage)?.CurrentPage is ContactsPage contacts) contacts.OnResumed();
        };
        return window;
    }

    // Pencere, isteği yapan sayfanınkidir; kapandıysa (null) yapılacak bir şey yoktur
    public static void ShowContacts(Window? window) => Show(window, Service<ContactsPage>());

    public static void ShowLogin(Window? window, string? message = null)
    {
        var page = Service<LoginPage>();
        page.ShowMessage(message);
        Show(window, page);
    }

    private static T Service<T>() where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();

    // Geri tuşuyla çıkıştan sonra listeye dönülemesin diye sayfa üst üste açılmaz, değiştirilir
    private static void Show(Window? window, Page page)
    {
        if (window == null) return;
        window.Page = new NavigationPage(page)
        {
            BarBackgroundColor = (Color)Current!.Resources["Charcoal"],
            BarTextColor = Colors.White
        };
    }
}
