using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using LibVLCSharp.WPF;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace AnimeScreenSaver;
public sealed class SaverWindow : Window
{
    private readonly CancellationTokenSource stop = new();
    private readonly ThemeService service;
    private readonly Settings settings;
    private readonly LibVLC vlc;
    private readonly MediaPlayer player;
    private readonly VideoView view;
    private readonly TextBlock overlay;
    private readonly DispatcherTimer inputTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private uint inputBaseline;
    private DateTime grace;
    public SaverWindow(Settings settings, ThemeService service)
    {
        this.settings = settings; this.service = service;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
        Background = Brushes.Black; Topmost = true; Cursor = System.Windows.Input.Cursors.None;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/AnisonIdle;component/Assets/AnisonIdle.ico"));
        Title = "AnisonIdle";
        vlc = new LibVLC("--no-video-title-show", "--no-osd");
        player = new MediaPlayer(vlc) { Mute = settings.Muted, Volume = settings.Volume, EnableMouseInput = false, EnableKeyInput = false };
        overlay = new TextBlock { Foreground = Brushes.White, FontSize = 21, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(32), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 850, Text = "Cargando AnimeThemes…" };
        // VideoView hosts its child in a separate overlay window to avoid WPF's HWND airspace issue.
        view = new VideoView { MediaPlayer = player, Content = overlay }; Content = view;
        inputTimer.Tick += (_, _) => { var tick = Native.InputTick; if (DateTime.UtcNow < grace) inputBaseline = tick; else if (tick != inputBaseline) Close(); };
        Loaded += async (_, _) => { grace = DateTime.UtcNow.AddSeconds(1.5); inputBaseline = Native.InputTick; inputTimer.Start(); await RunAsync(); };
        Closed += (_, _) => { inputTimer.Stop(); stop.Cancel(); };
    }
    private async Task RunAsync()
    {
        Task<(Theme Theme, string Path)>? next = null;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    var ready = await (next ?? service.PrepareAsync(settings, stop.Token)); next = null;
                    var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    void End(object? s, EventArgs e) => finished.TrySetResult(true);
                    void Error(object? s, EventArgs e) => finished.TrySetResult(false);
                    player.EndReached += End; player.EncounteredError += Error;
                    try
                    {
                        using var media = new Media(vlc, ready.Path, FromType.FromPath);
                        if (!player.Play(media)) throw new InvalidOperationException("VLC no pudo abrir el vídeo.");
                        overlay.Text = $"{ready.Theme.Anime}  ·  {ready.Theme.Type}\n{ready.Theme.Song}  {ready.Theme.Artists}";
                        overlay.BeginAnimation(OpacityProperty, null); overlay.Opacity = 0;
                        var fade = new DoubleAnimationUsingKeyFrames();
                        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.7))));
                        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(7))));
                        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(9))));
                        overlay.BeginAnimation(OpacityProperty, fade);
                        service.Trim(settings.CacheMegabytes, ready.Path);
                        next = service.PrepareAsync(settings, stop.Token);
                        // A watchdog also recovers stalled/corrupt media in full-theme mode.
                        var timeout = Task.Delay(TimeSpan.FromSeconds(settings.ChangeSeconds > 0 ? settings.ChangeSeconds : 600), stop.Token);
                        await Task.WhenAny(finished.Task, timeout).WaitAsync(stop.Token);
                    }
                    finally { player.EndReached -= End; player.EncounteredError -= Error; player.Stop(); }
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    Diagnostics.Log(ex);
                    next = null; overlay.BeginAnimation(OpacityProperty, null); overlay.Opacity = 1;
                    overlay.Text = "Reintentando en 30 segundos…\n" + ex.Message;
                    await Task.Delay(TimeSpan.FromSeconds(30), stop.Token);
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (next != null) try { await next; } catch { }
            view.MediaPlayer = null; player.Dispose(); vlc.Dispose(); stop.Dispose();
        }
    }
}





