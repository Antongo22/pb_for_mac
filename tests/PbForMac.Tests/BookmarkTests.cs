using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using PbForMac.Models;
using PbForMac.Services;
using PbForMac.ViewModels;
using PbForMac.ViewModels.Visuals;
using PbForMac.Views;

namespace PbForMac.Tests;

public class BookmarkTests
{
    private static ReportViewModel Report(Dialogs dialogs)
    {
        var model = new DataModel();
        model.AddSource(new DataSourceDefinition { TableName = "Продажи" }, TestData.Sales());
        var report = new ReportViewModel(model, dialogs, new RelayCommand(() => { }), new RelayCommand(() => { }), new RelayCommand(() => { }));
        report.LoadPages([
            new ReportPage { Name = "Главная", Visuals = [
                new() { Id = "slicer", Kind = VisualKind.Slicer, Table = "Продажи", CategoryField = "Регион", SelectedValues = ["Север"] },
                new() { Id = "panel", Kind = VisualKind.Text, Text = "Панель", IsVisible = false },
                new() { Id = "open", Kind = VisualKind.Button, Text = "Открыть", Action = DesignAction.ApplyBookmark, ActionTarget = "Окно" },
                new() { Id = "home", Kind = VisualKind.Button, Text = "Главная", Action = DesignAction.GoToPage, ActionTarget = "Главная" }
            ] },
            new ReportPage { Name = "Вторая", Visuals = [new() { Id = "other", Kind = VisualKind.Slicer, Table = "Продажи", CategoryField = "Регион", SelectedValues = ["Юг"] }] }
        ]);
        return report;
    }

    [AvaloniaFact]
    public async Task DisplayOnlyBookmark_ShowsPanelWithoutChangingFilters_AndRoundTrips()
    {
        var report = Report(new Dialogs());
        report.BookmarkCaptureData = false;
        report.BookmarkCaptureCurrentPage = false;
        report.Visuals.Single(v => v.Definition.Id == "panel").IsVisible = true;
        await report.AddBookmarkCommand.ExecuteAsync(null);
        report.Visuals.Single(v => v.Definition.Id == "panel").IsVisible = false;
        var slicer = report.Visuals.OfType<SlicerVisualViewModel>().Single();
        slicer.ClearSelection();
        slicer.Items.Single(i => i.Key == "Юг").IsSelected = true;
        await report.Visuals.OfType<DesignVisualViewModel>().Single(v => v.Definition.Id == "open").InvokeCommand.ExecuteAsync(null);
        Assert.True(report.Visuals.Single(v => v.Definition.Id == "panel").IsVisible);
        Assert.Equal(["Юг"], report.Visuals.OfType<SlicerVisualViewModel>().Single().Definition.SelectedValues);
        var saved = ReportSerializer.Deserialize(ReportSerializer.Serialize(new ReportDefinition { Pages = report.GetPages(), Bookmarks = report.GetBookmarks() }));
        Assert.True(saved.Pages[0].Visuals.Single(v => v.Id == "panel").IsVisible);
        Assert.False(saved.Bookmarks[0].CaptureData);
        Assert.False(saved.Bookmarks[0].CaptureCurrentPage);
        Assert.Equal(4, saved.Bookmarks[0].Visuals.Count);
    }

    [AvaloniaFact]
    public async Task DataBookmark_RestoresPageFiltersSlicersAndPage_WithoutResettingOtherPages()
    {
        var report = Report(new Dialogs());
        report.Filters.Add(new FilterItemViewModel(new FilterDefinition { Table = "Продажи", Column = "Кол-во", Operator = FilterOperator.GreaterThan, Value = "1" }, _ => { }));
        await report.AddBookmarkCommand.ExecuteAsync(null);
        report.Filters.Clear();
        report.Visuals.OfType<SlicerVisualViewModel>().Single().ClearSelection();
        report.GoToPage("Вторая");
        report.Bookmarks[0].Apply();
        Assert.Equal("Главная", report.SelectedPage!.Name);
        Assert.Equal("1", Assert.Single(report.Filters).Definition.Value);
        Assert.Equal(["Север"], report.Visuals.OfType<SlicerVisualViewModel>().Single().Definition.SelectedValues);
        Assert.Equal(["Юг"], report.GetPages()[1].Visuals[0].SelectedValues);
    }

    [AvaloniaFact]
    public async Task SelectedObjects_UpdateAndRename_PreserveUnrelatedVisualsAndButtonLinks()
    {
        var dialogs = new Dialogs();
        var report = Report(dialogs);
        report.BookmarkSelectedVisualsOnly = true;
        report.BookmarkCaptureData = false;
        var panel = report.Visuals.Single(v => v.Definition.Id == "panel");
        panel.IsBookmarkTarget = true;
        await report.AddBookmarkCommand.ExecuteAsync(null);
        panel.IsVisible = true;
        await report.Bookmarks[0].Update();
        panel.IsVisible = false;
        report.Visuals.Single(v => v.Definition.Id == "open").IsVisible = false;
        report.Bookmarks[0].Apply();
        Assert.True(report.Visuals.Single(v => v.Definition.Id == "panel").IsVisible);
        Assert.False(report.Visuals.Single(v => v.Definition.Id == "open").IsVisible);
        dialogs.Name = "Новое имя";
        await report.Bookmarks[0].Rename();
        Assert.Equal("Новое имя", report.Visuals.Single(v => v.Definition.Id == "open").ActionTarget);
        Assert.Equal("Новое имя", report.GetPages()[0].Visuals.Single(v => v.Id == "open").ActionTarget);
    }

    [AvaloniaFact]
    public void LegacyBookmarks_StillRestoreSlicers_AndVisibilityDefaultsToTrue()
    {
        var saved = ReportSerializer.Deserialize("""{"version":2,"pages":[{"name":"Главная","visuals":[{"id":"legacy","kind":"text"}]}],"bookmarks":[{"name":"Старое","pageName":"Главная","slicers":[{"visualId":"slicer","selectedValues":["Юг"]}]}]}""");
        Assert.True(saved.Pages[0].Visuals[0].IsVisible);
        var report = Report(new Dialogs());
        report.LoadBookmarks(saved.Bookmarks);
        report.Bookmarks[0].Apply();
        Assert.Equal(["Юг"], report.Visuals.OfType<SlicerVisualViewModel>().Single().Definition.SelectedValues);
    }

    [AvaloniaFact]
    public async Task CurrentPageNavigation_ShowsMessageForCanvasButtonAndTab_ThenNavigatesNormally()
    {
        var dialogs = new Dialogs();
        var report = Report(dialogs);
        await report.Visuals.OfType<DesignVisualViewModel>().Single(v => v.Definition.Id == "home").InvokeCommand.ExecuteAsync(null);
        await report.Pages[0].Select();
        Assert.Equal(2, dialogs.Messages.Count);
        Assert.All(dialogs.Messages, message => Assert.Contains("уже выбрана", message));
        await report.NavigateFromButtonAsync("Вторая");
        Assert.Equal("Вторая", report.SelectedPage!.Name);
        Assert.Equal(2, dialogs.Messages.Count);
    }

    [AvaloniaFact]
    public void HiddenVisual_IsAbsentFromCanvasButCanBeShownInObjectPane()
    {
        var report = Report(new Dialogs());
        var window = new Window { Width = 1400, Height = 1000, Content = new ReportView { DataContext = report } };
        window.Show();Dispatcher.UIThread.RunJobs();
        var tile = window.GetVisualDescendants().OfType<VisualTileView>().Single(t => ((VisualViewModel)t.DataContext!).Definition.Id == "panel");
        Assert.False(tile.IsVisible);
        var checkbox = window.GetVisualDescendants().OfType<CheckBox>().Single(c =>
            c.DataContext is VisualViewModel v && v.Definition.Id == "panel" && ToolTip.GetTip(c) as string == "Показывать объект");
        checkbox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(report.Visuals.Single(v => v.Definition.Id == "panel").IsVisible);
        Assert.True(tile.IsVisible);
        window.Close();
    }

    private sealed class Dialogs : IDialogService
    {
        public string Name { get; set; } = "Окно";
        public List<string> Messages { get; } = [];
        public Task<IReadOnlyList<string>> OpenFilesAsync(string t, IReadOnlyList<FileTypeFilter> f, bool m) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<string?> OpenFolderAsync(string t) => Task.FromResult<string?>(null);
        public Task<string?> SaveFileAsync(string t, string s, FileTypeFilter f) => Task.FromResult<string?>(null);
        public Task<IReadOnlyList<string>?> SelectItemsAsync(string t, string m, IReadOnlyList<string> i) => Task.FromResult<IReadOnlyList<string>?>(null);
        public Task<int> ChooseAsync(string t, string m, IReadOnlyList<string> o) => Task.FromResult(-1);
        public Task<string?> PromptAsync(string t, string m, string i = "") => Task.FromResult<string?>(Name);
        public Task ShowMessageAsync(string t, string m) { Messages.Add(m);return Task.CompletedTask; }
        public Task<bool> ConfirmAsync(string t, string m) => Task.FromResult(true);
    }
}
