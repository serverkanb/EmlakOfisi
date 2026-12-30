using Android.App;
using Android.Runtime;

namespace EmlakOfisi.Mobile;

#if DEBUG
[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
[Application(UsesCleartextTraffic = false)]
#endif
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership)
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
