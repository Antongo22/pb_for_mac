using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PbForMac.Models;
using PbForMac.Services;

namespace PbForMac.Controls;

/// <summary>Local embedded images, including animated GIF/WebP. No network access.</summary>
public sealed class MediaImage : Image
{
    public static readonly StyledProperty<MediaAsset?> AssetProperty = AvaloniaProperty.Register<MediaImage, MediaAsset?>(nameof(Asset));
    public static readonly StyledProperty<string?> ErrorMessageProperty = AvaloniaProperty.Register<MediaImage, string?>(nameof(ErrorMessage));
    public static readonly StyledProperty<bool> HasErrorProperty = AvaloniaProperty.Register<MediaImage, bool>(nameof(HasError));
    public MediaAsset? Asset { get => GetValue(AssetProperty); set => SetValue(AssetProperty, value); }
    public string? ErrorMessage => GetValue(ErrorMessageProperty);
    public bool HasError => GetValue(HasErrorProperty);
    private readonly DispatcherTimer _timer;
    private readonly List<Visual> _ancestors = [];
    private MediaFrames? _frames;
    private bool _attached, _playing;
    private int _index, _loops;
    internal int CurrentFrame => _index;
    internal bool IsAnimationRunning => _timer.IsEnabled;

    public MediaImage()
    {
        _timer = new DispatcherTimer();
        _timer.Tick += (_, _) => Advance();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AssetProperty) { Release(); SetValue(HasErrorProperty, false); SetValue(ErrorMessageProperty, null); UpdatePlayback(); }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        foreach (var visual in this.GetSelfAndVisualAncestors()) { _ancestors.Add(visual); visual.PropertyChanged += VisibilityChanged; }
        UpdatePlayback();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        foreach (var visual in _ancestors) visual.PropertyChanged -= VisibilityChanged;
        _ancestors.Clear();
        Release();
        base.OnDetachedFromVisualTree(e);
    }

    private void VisibilityChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty) Dispatcher.UIThread.Post(UpdatePlayback);
    }

    private void UpdatePlayback()
    {
        if (!_attached || !IsEffectivelyVisible) { _timer.Stop(); _playing = false; return; }
        if (Asset is null || HasError || _playing) return;
        try
        {
            _frames ??= new MediaFrames(Asset);
            _index = _loops = 0;
            _frames.Decode(0);
            Source = _frames.Bitmap;
            InvalidateVisual();
            _playing = true;
            if (_frames.FrameCount > 1) { _timer.Interval = _frames.Duration(0); _timer.Start(); }
        }
        catch (Exception e) { Fail(e); }
    }

    internal void Advance()
    {
        if (!_attached || !IsEffectivelyVisible) { UpdatePlayback(); return; }
        if (_frames is null || _frames.FrameCount <= 1) return;
        var next = _index + 1;
        if (next == _frames.FrameCount)
        {
            if (_frames.RepetitionCount >= 0 && _loops >= _frames.RepetitionCount) { _timer.Stop(); return; }
            _loops++; next = 0;
        }
        try { _frames.Decode(next); _index = next; _timer.Interval = _frames.Duration(next); InvalidateVisual(); }
        catch (Exception e) { Fail(e); }
    }

    private void Fail(Exception error) { Release(); SetValue(ErrorMessageProperty, error.Message); SetValue(HasErrorProperty, true); }
    private void Release() { _timer.Stop(); _playing = false; Source = null; _frames?.Dispose(); _frames = null; }
}
