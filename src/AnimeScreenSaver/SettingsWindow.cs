using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AnimeScreenSaver;
public partial class SettingsWindow : Window
{
    public event EventHandler? SettingsSaved;
    private readonly Settings settings;
    private readonly ThemeService service;
    private readonly Action test;

    public SettingsWindow(Settings settings, ThemeService service, Action test)
    {
        InitializeComponent();
        this.settings = settings; this.service = service; this.test = test;
        // Fit the initial window to smaller displays while keeping the footer accessible.
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(Height, MaxHeight);
        IdleInput.Text = settings.IdleMinutes.ToString(CultureInfo.CurrentCulture);
        SecondsInput.Text = settings.ChangeSeconds.ToString();
        HistoryInput.Text = settings.HistorySize.ToString();
        CacheInput.Text = settings.CacheMegabytes.ToString();
        BothFilter.IsChecked = settings.Filter == "Ambos";
        OpFilter.IsChecked = settings.Filter == "OP";
        EdFilter.IsChecked = settings.Filter == "ED";
        MuteInput.IsChecked = settings.Muted;
        VolumeInput.Value = settings.Volume;
    }

    private void Status(string message, bool error = false)
    {
        StatusText.Text = message;
        StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(error ? "#AA365C" : "#655080"));
        StatusText.Visibility = Visibility.Visible;
    }

    private bool Invalid(TextBox input, string message)
    {
        Status(message, true); input.Focus(); input.SelectAll(); return false;
    }

    private bool Save()
    {
        // Validate before applying anything; keep the form open with focus on the invalid field.
        if (!double.TryParse(IdleInput.Text, out var idle) || !double.IsFinite(idle) || idle < 0.1 || idle > 1440)
            return Invalid(IdleInput, "Elige un tiempo de inactividad entre 0,1 y 1440 minutos.");
        if (!int.TryParse(SecondsInput.Text, out var seconds) || seconds < 0 || seconds > 3600)
            return Invalid(SecondsInput, "Elige 0 para el tema completo o un intervalo de 1 a 3600 segundos.");
        if (!int.TryParse(HistoryInput.Text, out var history) || history < 0 || history > 500)
            return Invalid(HistoryInput, "El historial debe estar entre 0 y 500 temas.");
        if (!int.TryParse(CacheInput.Text, out var cache) || cache < 256 || cache > 16384)
            return Invalid(CacheInput, "El tamaño de caché debe estar entre 256 y 16384 MB.");

        // Write a validated copy first, so a failed disk write cannot change active settings.
        var updated = settings with { IdleMinutes = idle, ChangeSeconds = seconds, HistorySize = history,
            CacheMegabytes = cache, Filter = OpFilter.IsChecked == true ? "OP" : EdFilter.IsChecked == true ? "ED" : "Ambos",
            Muted = MuteInput.IsChecked == true, Volume = (int)VolumeInput.Value };
        try { updated.Save(); }
        catch (Exception ex) { Status("No se pudieron guardar los ajustes: " + ex.Message, true); return false; }
        settings.IdleMinutes = updated.IdleMinutes; settings.ChangeSeconds = updated.ChangeSeconds;
        settings.HistorySize = updated.HistorySize; settings.CacheMegabytes = updated.CacheMegabytes;
        settings.Filter = updated.Filter; settings.Muted = updated.Muted; settings.Volume = updated.Volume;
        return true;
    }

    private void SaveAndClose(object sender, RoutedEventArgs e)
    {
        if (!Save()) return;
        // Notify the application before Closed, otherwise the nonresident app would exit.
        SettingsSaved?.Invoke(this, EventArgs.Empty);
        Close();
    }
    private void TestSaver(object sender, RoutedEventArgs e) { if (Save()) { Status("Ajustes guardados. Preparando tu pausa musical…"); test(); } }
    private void ClearCache(object sender, RoutedEventArgs e)
    {
        try { service.Clear(); Status("Caché limpiada. Los vídeos se descargarán cuando vuelvan a reproducirse."); }
        catch (Exception ex) { Status("No se pudo limpiar la caché: " + ex.Message, true); }
    }
}

