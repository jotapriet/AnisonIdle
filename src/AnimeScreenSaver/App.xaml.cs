using System.Windows;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Forms = System.Windows.Forms;

namespace AnimeScreenSaver;
public partial class App : System.Windows.Application
{
    private ThemeService service = null!;
    private Settings settings = null!;
    private SaverWindow? saver;
    private SettingsWindow? config;
    private Forms.NotifyIcon? tray;
    private DispatcherTimer? idle;
    private bool resident;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var mode = e.Args.FirstOrDefault()?.ToLowerInvariant() ?? "/c";
        // Preview deliberately stays lightweight and never opens a full-screen window.
        if (mode.StartsWith("/p")) { Shutdown(); return; }
        try { Core.Initialize(); service = new ThemeService(); settings = Settings.Load(); }
        catch (Exception ex) { System.Windows.MessageBox.Show("No se pudo inicializar VLC: " + ex.Message); Shutdown(1); return; }
        if (mode == "--background") StartBackground();
        else if (mode.StartsWith("/s") || mode == "--test") ShowSaver();
        else ShowSettings();
    }

    private void StartBackground()
    {
        // Saving settings can enter resident mode; subsequent saves must not add another timer/icon.
        if (resident) return;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ajustes", null, (_, _) => Dispatcher.Invoke(ShowSettings));
        menu.Items.Add("Probar", null, (_, _) => Dispatcher.Invoke(ShowSaver));
        menu.Items.Add("Salir", null, (_, _) => Dispatcher.Invoke(() => Shutdown()));
        using var iconStream = GetResourceStream(new Uri("pack://application:,,,/AnisonIdle;component/Assets/AnisonIdle.ico")).Stream;
        using var sourceIcon = new System.Drawing.Icon(iconStream);
        tray = new Forms.NotifyIcon { Icon = (System.Drawing.Icon)sourceIcon.Clone(), Text = "AnisonIdle · Activo", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowSettings);
        idle = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        idle.Tick += (_, _) => CheckIdle();
        resident = true;
        idle.Start();
    }

    private void CheckIdle()
    {
        if (saver == null && config == null && Native.Idle.TotalMinutes >= settings.IdleMinutes) ShowSaver();
    }
    private void ShowSaver()
    {
        if (saver != null) return;
        saver = new SaverWindow(settings with { }, service);
        saver.Closed += (_, _) => { saver = null; if (!resident && config == null) Shutdown(); };
        saver.Show();
    }
    private void ShowSettings()
    {
        if (saver != null) return;
        if (config != null) { config.Activate(); return; }
        config = new SettingsWindow(settings, service, ShowSaver);
        config.SettingsSaved += (_, _) =>
        {
            StartBackground();
            tray?.ShowBalloonTip(4000, "AnisonIdle sigue activo",
                $"El protector se activará tras {settings.IdleMinutes} minutos sin usar el ratón ni el teclado. Puedes salir desde el icono de bandeja.", Forms.ToolTipIcon.Info);
        };
        config.Closed += (_, _) => { config = null; if (!resident && saver == null) Shutdown(); };
        config.Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        idle?.Stop();
        if (tray != null) { var icon = tray.Icon; var menu = tray.ContextMenuStrip; tray.Dispose(); icon?.Dispose(); menu?.Dispose(); }
        service?.Dispose(); base.OnExit(e);
    }
}




