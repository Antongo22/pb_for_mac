using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using PbForMac.Controls;
using PbForMac.Models;
using PbForMac.Services;
using PbForMac.ViewModels;
using PbForMac.ViewModels.Visuals;

namespace PbForMac.Tests;

public class MediaTests
{
    private const string Gif = "R0lGODlhAwADAIEAAP8AAAAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQICAAAACwAAAAAAwADAAAIBwABCBw4MCAAIfkEDAwAAAAsAAAAAAMAAwCBAAD/AAAAAAAAAAAACAcAAQgcODAgACH5BAkKAAEALAAAAAADAAMAgQCAAAAAAAAAAAAAAAgHAAEIHDgwIAA7";
    private const string Webp = "UklGRrQAAABXRUJQVlA4WAoAAAACAAAAAgAAAgAAQU5JTQYAAAAAAAAAAABBTk1GKAAAAAAAAAAAAAIAAAIAAFAAAAJWUDhMDwAAAC8CgAAABxD9j/4HIqL/AQBBTk1GKAAAAAAAAAAAAAIAAAIAAHgAAABWUDhMDwAAAC8CgAAABxDR//4HIqL/AQBBTk1GKAAAAAAAAAAAAAIAAAIAAGQAAABWUDhMDwAAAC8CgAAAB1DAiP4HIqL/AQA=";
    private static MediaAsset Asset(string data = Gif) => new() { Name = "test.gif", Data = data };
    private static ReportViewModel Report(Dialogs dialogs) => new(new DataModel(), dialogs, new RelayCommand(() => { }), new RelayCommand(() => { }), new RelayCommand(() => { }));

    [AvaloniaTheory]
    [InlineData(Gif)]
    [InlineData(Webp)]
    public void Animation_DecodesDifferentFrames_AndCanRestart(string data)
    {
        using var frames = new MediaFrames(Asset(data));
        Assert.Equal(3, frames.FrameCount);
        byte[] Pixel() { using var pixels = frames.Bitmap.Lock(); var result = new byte[4]; Marshal.Copy(pixels.Address, result, 0, 4); return result; }
        frames.Decode(0);Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel());
        frames.Decode(1);Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel());
        frames.Decode(2);Assert.Equal(new byte[] { 0, 128, 0, 255 }, Pixel());
        frames.Decode(0);Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel());
        Assert.Equal(TimeSpan.FromMilliseconds(80), frames.Duration(0));
    }

    [AvaloniaFact]
    public void Animation_StopsWhenAncestorHidden_RestartsAndDisposesOnDetach()
    {
        var image = new MediaImage { Asset = Asset() };var parent = new Border { Child = image };
        var window = new Window { Width = 100, Height = 100, Content = parent };window.Show();Dispatcher.UIThread.RunJobs();
        Assert.True(image.IsAnimationRunning);image.Advance();Assert.Equal(1, image.CurrentFrame);
        parent.IsVisible = false;Dispatcher.UIThread.RunJobs();Assert.False(image.IsAnimationRunning);
        parent.IsVisible = true;Dispatcher.UIThread.RunJobs();Assert.True(image.IsAnimationRunning);Assert.Equal(0, image.CurrentFrame);
        window.Close();Dispatcher.UIThread.RunJobs();Assert.False(image.IsAnimationRunning);Assert.Null(image.Source);
    }

    [AvaloniaFact]
    public void Animation_TimerAdvancesThroughAllFrames()
    {
        var image = new MediaImage { Asset = Asset() };
        var window = new Window { Content = image };window.Show();
        var seen = new HashSet<int> { image.CurrentFrame };
        var frame = new DispatcherFrame();
        using var sample = DispatcherTimer.Run(() => { seen.Add(image.CurrentFrame);return true; }, TimeSpan.FromMilliseconds(10));
        using var stop = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(450));
        try { Dispatcher.UIThread.PushFrame(frame);Assert.True(seen.SetEquals([0, 1, 2])); }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CorruptMedia_ShowsError_AndCanBeReplaced()
    {
        var image = new MediaImage { Asset = new MediaAsset { Name = "bad", Data = "not base64" } };
        var window = new Window { Content = image };window.Show();Dispatcher.UIThread.RunJobs();
        Assert.True(image.HasError);Assert.False(image.IsAnimationRunning);
        image.Asset = Asset();Dispatcher.UIThread.RunJobs();Assert.False(image.HasError);Assert.NotNull(image.Source);
        window.Close();
    }

    [AvaloniaFact]
    public void EmbeddedMedia_RoundTripsImagesBackgroundsClonesAndPageChanges()
    {
        var report = Report(new Dialogs());
        report.LoadPages([
            new ReportPage { Name = "One", BackgroundImage = Asset(Webp), BackgroundImageStretch = Stretch.Uniform,
                Visuals = [new() { Id = "img", Kind = VisualKind.Image, Image = Asset(), ImageStretch = Stretch.Fill, IsVisible = false },
                    new() { Kind = VisualKind.Shape, BackgroundImage = Asset(Webp) }] },
            new ReportPage { Name = "Two" }
        ]);
        report.GoToPage("Two");Assert.Null(report.PageImage);
        report.GoToPage("One");Assert.Equal(Webp, report.PageImage!.Data);
        var copy = report.Visuals[0].Definition.Clone();Assert.Equal(Gif, copy.Image!.Data);Assert.Equal(Stretch.Fill, copy.ImageStretch);
        var saved = ReportSerializer.Deserialize(ReportSerializer.Serialize(new ReportDefinition { Pages = report.GetPages() }));
        Assert.Equal(Gif, saved.Pages[0].Visuals[0].Image!.Data);Assert.False(saved.Pages[0].Visuals[0].IsVisible);
        Assert.Equal(Webp, saved.Pages[0].BackgroundImage!.Data);Assert.Equal(Webp, saved.Pages[0].Visuals[1].BackgroundImage!.Data);
        using var decoder = new MediaFrames(saved.Pages[0].Visuals[0].Image!);decoder.Decode(1);
    }

    [AvaloniaFact]
    public async Task ImageChooser_EmbedsFile_AndCancelKeepsExistingImage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".gif");File.WriteAllBytes(path, Convert.FromBase64String(Gif));
        try
        {
            var dialogs = new Dialogs { Path = path };var report = Report(dialogs);
            report.DesignKinds.Single(k => k.Kind == VisualKind.Image).Add();
            var image = Assert.IsType<ImageVisualViewModel>(Assert.Single(report.Visuals));
            await image.ChooseImageCommand.ExecuteAsync(null);Assert.Equal(Gif, image.ImageAsset!.Data);Assert.False(image.HasMessage);
            await report.ChoosePageImageCommand.ExecuteAsync(null);Assert.Equal(Gif, report.PageImage!.Data);
            dialogs.Path = null;await image.ChooseImageCommand.ExecuteAsync(null);Assert.Equal(Gif, image.ImageAsset!.Data);
            File.Delete(path);using var frames = new MediaFrames(image.ImageAsset);frames.Decode(1);
        }
        finally { File.Delete(path); }
    }

    [AvaloniaTheory]
    [InlineData("http://службапоконтракту.рф/", true)]
    [InlineData("https://example.com/page?q=1", true)]
    [InlineData("file:///tmp/file", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("example.com", false)]
    public async Task LinkAction_UsesBrowserLauncherForWebAddressesOnly(string address, bool valid)
    {
        var dialogs = new Dialogs();var report = Report(dialogs);
        report.LoadPages([new ReportPage { Visuals = [new() { Kind = VisualKind.Button, Action = DesignAction.OpenUrl, ActionTarget = address }] }]);
        await ((DesignVisualViewModel)report.Visuals[0]).InvokeCommand.ExecuteAsync(null);
        Assert.Equal(valid, dialogs.Opened is not null);
        if (valid) { Assert.Equal(new Uri(address).IdnHost, dialogs.Opened!.Host);Assert.Empty(dialogs.Errors); }
        else Assert.Single(dialogs.Errors);
    }

    private sealed class Dialogs : IDialogService
    {
        public string? Path { get; set; } public Uri? Opened { get; private set; } public List<string> Errors { get; } = [];
        public Task<IReadOnlyList<string>> OpenFilesAsync(string t, IReadOnlyList<FileTypeFilter> f, bool m) => Task.FromResult<IReadOnlyList<string>>(Path is null ? [] : [Path]);
        public Task<string?> OpenFolderAsync(string t) => Task.FromResult<string?>(null);
        public Task<string?> SaveFileAsync(string t,string s,FileTypeFilter f) => Task.FromResult<string?>(null);
        public Task<IReadOnlyList<string>?> SelectItemsAsync(string t,string m,IReadOnlyList<string> i) => Task.FromResult<IReadOnlyList<string>?>(null);
        public Task<int> ChooseAsync(string t,string m,IReadOnlyList<string> o) => Task.FromResult(-1);
        public Task<string?> PromptAsync(string t,string m,string i="") => Task.FromResult<string?>(null);
        public Task ShowMessageAsync(string t,string m) { Errors.Add(m);return Task.CompletedTask; }
        public Task<bool> ConfirmAsync(string t,string m) => Task.FromResult(true);
        public Task<bool> OpenUriAsync(Uri uri) { Opened=uri;return Task.FromResult(true); }
    }
}
