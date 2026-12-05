using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PbForMac.Models;
using PbForMac.Services;
using PbForMac.ViewModels.Visuals;

namespace PbForMac.ViewModels;

/// <summary>Кнопка типа визуала в панели «Визуализации».</summary>
public sealed class VisualKindItem(VisualKind kind, string label, string iconPath, Action<VisualKind> add)
{
    public VisualKind Kind { get; } = kind;
    public string Label { get; } = label;
    private Geometry? _icon;

    // Разбирается при первом обращении из разметки, чтобы view-модели создавались и без платформы Avalonia (в тестах).
    public Geometry Icon => _icon ??= StreamGeometry.Parse(iconPath);

    public void Add() => add(Kind);
}

/// <summary>Вкладка «Отчёт»: холст дашборда, визуалы, панель полей и фильтры страницы.</summary>
public sealed partial class ReportViewModel : ViewModelBase
{
    private readonly IDialogService _dialogs;

    public ReportViewModel(DataModel model, IDialogService dialogs, IRelayCommand importCommand, IRelayCommand importFolderCommand,
        IRelayCommand openSampleCommand)
    {
        Model = model;
        Query = new ModelQuery(model);
        _dialogs = dialogs;
        ImportCommand = importCommand;
        ImportFolderCommand = importFolderCommand;
        OpenSampleCommand = openSampleCommand;
        _selectedOperator = Labels.FilterOperators[0];
        Visuals.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsEmpty));
            UpdateBoardSize();
        };
        Model.Changed += (_, _) => OnModelChanged();

        VisualKinds =
        [
            new(VisualKind.Column, "Гистограмма", "M4,20 V12 H8 V20 Z M10,20 V5 H14 V20 Z M16,20 V9 H20 V20 Z", AddOrChangeVisual),
            new(VisualKind.Bar, "Линейчатая диаграмма", "M4,4 H15 V8 H4 Z M4,10 H20 V14 H4 Z M4,16 H10 V20 H4 Z", AddOrChangeVisual),
            new(VisualKind.Line, "График", "M3.5 18.49l6-6.01 4 4L22 6.92l-1.41-1.41-7.09 7.97-4-4L2 16.99z", AddOrChangeVisual),
            new(VisualKind.Area, "Диаграмма с областями", "M3,20 L3,14 L8,8 L13,12 L21,4 L21,20 Z", AddOrChangeVisual),
            new(VisualKind.Pie, "Круговая диаграмма",
                "M11 2v20c-5.07-.5-9-4.79-9-10s3.93-9.5 9-10zm2.03 0v8.99H22c-.47-4.74-4.24-8.52-8.97-8.99zm0 11.01V22c4.74-.47 8.5-4.25 8.97-8.99h-8.97z",
                AddOrChangeVisual),
            new(VisualKind.Scatter, "Точечная диаграмма",
                "M5,14 a2,2 0 1,0 4,0 a2,2 0 1,0 -4,0 Z M10,8 a2,2 0 1,0 4,0 a2,2 0 1,0 -4,0 Z M15,15 a2,2 0 1,0 4,0 a2,2 0 1,0 -4,0 Z M16,6 a2,2 0 1,0 4,0 a2,2 0 1,0 -4,0 Z M3,21 H21 V22 H3 Z M3,2 H4 V22 H3 Z",
                AddOrChangeVisual),
            new(VisualKind.Card, "Карточка", "M3,5 H21 V19 H3 Z M5,7 V17 H19 V7 Z M7,11 H17 V13 H7 Z", AddOrChangeVisual),
            new(VisualKind.Table, "Таблица",
                "M3,4 H21 V20 H3 Z M5,9 V12 H11 V9 Z M13,9 V12 H19 V9 Z M5,14 V18 H11 V14 Z M13,14 V18 H19 V14 Z",
                AddOrChangeVisual),
            new(VisualKind.Matrix, "Матрица",
                "M3,4 H21 V20 H3 Z M3,9 H21 M3,14 H21 M9,4 V20 M15,4 V20",
                AddOrChangeVisual),
            new(VisualKind.Slicer, "Срез",
                "M3,4 H8 V9 H3 Z M10,5.5 H21 V7.5 H10 Z M3,10 H8 V15 H3 Z M10,11.5 H21 V13.5 H10 Z M3,16 H8 V21 H3 Z M10,17.5 H21 V19.5 H10 Z",
                AddOrChangeVisual),
        ];
        DesignKinds =
        [
            new(VisualKind.Shape, "Фигура", "M4,6 H20 V18 H4 Z", AddOrChangeVisual),
            new(VisualKind.Text, "Текст", "M4,6 H20 M4,12 H16 M4,18 H18", AddOrChangeVisual),
            new(VisualKind.Button, "Кнопка", "M4,8 H20 V16 H4 Z M8,12 H16", AddOrChangeVisual),
            new(VisualKind.Image, "Изображение / GIF", "M3,3 H21 V21 H3 Z M5,18 L10,11 L14,15 L17,10 L20,18 Z", AddOrChangeVisual),
        ];
        EnsureDefaultPage();
    }

    public DataModel Model { get; }

    /// <summary>Запросы с учётом связей; пересоздаётся при каждом изменении модели.</summary>
    public ModelQuery Query { get; private set; }
    public IRelayCommand ImportCommand { get; }
    public IRelayCommand ImportFolderCommand { get; }
    public IRelayCommand OpenSampleCommand { get; }
    public IReadOnlyList<VisualKindItem> VisualKinds { get; }
    public IReadOnlyList<VisualKindItem> DesignKinds { get; }

    /// <summary>Шаг сетки текущей страницы, px.</summary>
    public double SnapStep => GridStep < 1 ? 1 : (double)GridStep;
    public ObservableCollection<VisualViewModel> Visuals { get; } = [];
    public ObservableCollection<string> TableNames { get; } = [];
    public ObservableCollection<FieldTableNode> FieldTables { get; } = [];
    public ObservableCollection<FilterItemViewModel> Filters { get; } = [];
    public ObservableCollection<ReportPageItem> Pages { get; } = [];
    public ObservableCollection<ReportBookmarkItem> Bookmarks { get; } = [];
    public ObservableCollection<string> FilterColumns { get; } = [];
    public IReadOnlyList<Option<FilterOperator>> FilterOperators => Labels.FilterOperators;

    /// <summary>Рендерит холст в PNG; задаётся представлением.</summary>
    public Func<string, Task>? ExportBoard { get; set; }

    public bool IsEmpty => Visuals.Count == 0;
    public bool HasData => Model.Tables.Count > 0;
    public bool HasSelection => SelectedVisual is not null;
    public bool HasFilters => Filters.Count > 0;
    public bool CanDeletePage => Pages.Count > 1;
    public bool HasBookmarks => Bookmarks.Count > 0;
    [ObservableProperty] private bool _bookmarkCaptureData = true;
    [ObservableProperty] private bool _bookmarkCaptureDisplay = true;
    [ObservableProperty] private bool _bookmarkCaptureCurrentPage = true;
    [ObservableProperty] private bool _bookmarkSelectedVisualsOnly;
    public bool FilterNeedsValue => Labels.OperatorNeedsValue(SelectedOperator.Value);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private VisualViewModel? _selectedVisual;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDeletePage))]
    private ReportPageItem? _selectedPage;

    [ObservableProperty]
    private double _boardWidth = 1280;

    [ObservableProperty]
    private double _boardHeight = 760;

    [ObservableProperty]
    private string? _pageBackground;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageImageName))]
    private MediaAsset? _pageImage;
    [ObservableProperty] private Option<Stretch> _pageImageStretch = Labels.Find(Stretch.UniformToFill);
    public string PageImageName => PageImage?.Name ?? "Без изображения";
    public IReadOnlyList<Option<Stretch>> ImageStretches => Labels.ImageStretches;
    partial void OnPageImageChanged(MediaAsset? value) { if (!_syncPage && SelectedPage is not null) SelectedPage.BackgroundImage = value; }
    partial void OnPageImageStretchChanged(Option<Stretch> value) { if (!_syncPage && SelectedPage is not null) SelectedPage.BackgroundImageStretch = value.Value; }

    private async Task<MediaAsset?> PickImageAsync()
    {
        var files = await _dialogs.OpenFilesAsync("Изображение или GIF", [new FileTypeFilter("Изображения и анимация", [".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp"])], false);
        if (files.Count == 0) return null;
        try { return MediaFrames.Import(files[0]); }
        catch (Exception e) { await _dialogs.ShowMessageAsync("Не удалось открыть изображение", e.Message); return null; }
    }
    public async Task ChooseImageAsync(VisualViewModel visual, bool background)
    {
        if (await PickImageAsync() is not { } asset) return;
        if (background) visual.VisualBackgroundImage = asset;
        else visual.ImageAsset = asset;
    }
    [RelayCommand] private async Task ChoosePageImageAsync() { if (await PickImageAsync() is { } asset) PageImage = asset; }
    [RelayCommand] private void ClearPageImage() => PageImage = null;

    [ObservableProperty]
    private decimal _pageWidth = 1280;

    [ObservableProperty]
    private decimal _pageHeight = 760;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SnapStep))]
    private decimal _gridStep = 10;

    [ObservableProperty]
    private decimal _gap = 20;

    private bool _syncPage;

    /// <summary>Масштаб холста; при <see cref="FitToWidth"/> подбирается представлением.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomText))]
    private double _zoom = 1;

    [ObservableProperty]
    private bool _fitToWidth = true;

    public string ZoomText => $"{Zoom:P0}";

    [ObservableProperty]
    private string? _filterTable;

    [ObservableProperty]
    private string? _filterColumn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilterNeedsValue))]
    private Option<FilterOperator> _selectedOperator;

    [ObservableProperty]
    private string? _filterValue;

    [ObservableProperty]
    private string? _filterError;

    partial void OnSelectedVisualChanged(VisualViewModel? oldValue, VisualViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    partial void OnFilterTableChanged(string? value) => UpdateFilterColumns();

    private void OnModelChanged()
    {
        Query = new ModelQuery(Model);
        var names = Model.Tables.Select(t => t.TableName).ToList();
        if (!names.SequenceEqual(TableNames))
        {
            TableNames.Clear();
            foreach (var name in names)
                TableNames.Add(name);
        }
        if (FilterTable is null || !TableNames.Contains(FilterTable))
            FilterTable = TableNames.FirstOrDefault();
        UpdateFilterColumns();
        RebuildFieldTables();
        OnPropertyChanged(nameof(HasData));

        foreach (var visual in Visuals)
            visual.OnModelChanged();
    }

    private void RebuildFieldTables()
    {
        FieldTables.Clear();
        foreach (DataTable table in Model.Tables)
        {
            var columns = table.Columns.Cast<DataColumn>()
                .Select(c => new FieldColumnItem(table.TableName, c.ColumnName, TypeInference.FromClr(c.DataType), AssignFieldFromPane));
            FieldTables.Add(new FieldTableNode(table.TableName, columns));
        }

        if (Model.Measures.Count > 0)
        {
            var measures = Model.Measures
                .OrderBy(m => m.Name)
                .Select(m => new FieldColumnItem(MeasureRef.PaneTable, m.Name, ColumnType.Decimal, AssignFieldFromPane));
            FieldTables.Add(new FieldTableNode(MeasureRef.PaneTable, measures));
        }
    }

    /// <summary>Клик по полю в панели «Поля» — назначает его выбранному визуалу.</summary>
    private void AssignFieldFromPane(FieldColumnItem field)
    {
        if (SelectedVisual is null)
        {
            var definition = new VisualDefinition { Kind = VisualKind.Column, Table = field.Table };
            (definition.Width, definition.Height) = DefaultSize(VisualKind.Column);
            (definition.X, definition.Y) = FindFreeSpot(definition.Width, definition.Height);
            SelectedVisual = AddVisual(definition);
        }
        SelectedVisual.AssignField(field.Table, field.Name);
    }

    private void UpdateFilterColumns()
    {
        var selected = FilterColumn;
        FilterColumns.Clear();
        if (Model.GetTable(FilterTable) is { } table)
        {
            foreach (DataColumn column in table.Columns)
                FilterColumns.Add(column.ColumnName);
        }
        FilterColumn = FilterColumns.Contains(selected ?? "") ? selected : FilterColumns.FirstOrDefault();
    }

    /// <summary>
    /// Фильтры страницы и срезов (кроме среза <paramref name="exclude"/>). Какие из них действуют на визуал,
    /// решает <see cref="ModelQuery"/>: фильтры своей таблицы и связанных с ней справочников.
    /// </summary>
    public IEnumerable<FilterDefinition> ActiveFilters(VisualViewModel? exclude)
    {
        foreach (var filter in Filters)
            yield return filter.Definition;
        foreach (var slicer in Visuals.OfType<SlicerVisualViewModel>())
        {
            if (slicer != exclude && slicer.ActiveFilter is { } f)
                yield return f;
        }
    }

    public void RefreshAll(VisualViewModel? except = null)
    {
        foreach (var visual in Visuals)
        {
            if (visual != except)
                visual.Refresh();
        }
    }

    /// <summary>Визуал изменил набор фильтров (срез) — пересчитываем остальные.</summary>
    public void OnVisualFiltersChanged(VisualViewModel source)
    {
        if (source is SlicerVisualViewModel)
            RefreshAll(source);
    }

    public void Select(VisualViewModel? visual) => SelectedVisual = visual;

    [RelayCommand]
    private void ClearSelection() => SelectedVisual = null;

    /// <summary>Удаляет визуал с дашборда после подтверждения пользователя.</summary>
    public async Task DeleteAsync(VisualViewModel visual)
    {
        if (!Visuals.Contains(visual))
            return;
        if (!await _dialogs.ConfirmAsync("Удалить визуал",
                $"Удалить «{visual.DisplayTitle}» ({visual.KindLabel.ToLowerInvariant()}) с дашборда?"))
            return;
        Remove(visual);
    }

    private void Remove(VisualViewModel visual)
    {
        visual.PropertyChanged -= OnVisualPropertyChanged;
        Visuals.Remove(visual);
        if (SelectedVisual == visual)
            SelectedVisual = null;
        if (visual is SlicerVisualViewModel)
            RefreshAll();
    }

    [RelayCommand]
    private Task DeleteSelectedAsync() =>
        SelectedVisual is null ? Task.CompletedTask : DeleteAsync(SelectedVisual);

    public void Duplicate(VisualViewModel visual)
    {
        var copy = visual.Definition.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.SelectedValues = [];
        (copy.X, copy.Y) = FindFreeSpot(copy.Width, copy.Height);
        SelectedVisual = AddVisual(copy);
    }

    /// <summary>Клик по типу визуала: меняет тип выбранного визуала или добавляет новый.</summary>
    private void AddOrChangeVisual(VisualKind kind)
    {
        var design = IsDesignKind(kind);
        if (!design && SelectedVisual is { } selected && !selected.IsDesign)
        {
            if (selected.Kind != kind)
                ChangeKind(selected, kind);
            return;
        }

        var definition = new VisualDefinition { Kind = kind };
        (definition.Width, definition.Height) = DefaultSize(kind);
        (definition.X, definition.Y) = FindFreeSpot(definition.Width, definition.Height);
        if (design)
            ApplyDesignDefaults(definition);
        else
            AutoFill(definition, Model.GetTable(FilterTable) ?? Model.Tables.FirstOrDefault());
        SelectedVisual = AddVisual(definition);
    }

    private static bool IsDesignKind(VisualKind kind) =>
        kind is VisualKind.Shape or VisualKind.Text or VisualKind.Button or VisualKind.Image;

    private static void ApplyDesignDefaults(VisualDefinition definition)
    {
        definition.ShowTitle = false;
        definition.Table = null;
        definition.FontSize = 16;
        definition.Padding = 8;
        switch (definition.Kind)
        {
            case VisualKind.Image:
                definition.Fill = "transparent";
                definition.StrokeThickness = 0;
                definition.Padding = 0;
                break;
            case VisualKind.Shape:
                definition.Shape = ShapeKind.Rounded;
                definition.Fill = "#F3F2F1";
                definition.Stroke = "#C8C6C4";
                definition.StrokeThickness = 1;
                definition.CornerRadius = 12;
                break;
            case VisualKind.Button:
                definition.Fill = "#118DFF";
                definition.Stroke = "#0F6CBD";
                definition.StrokeThickness = 1;
                definition.CornerRadius = 6;
                definition.Foreground = "#FFFFFF";
                definition.Text = "Кнопка";
                definition.Bold = true;
                definition.Align = DesignAlign.Center;
                definition.FontSize = 14;
                break;
            case VisualKind.Text:
                definition.Fill = "transparent";
                definition.StrokeThickness = 0;
                definition.Foreground = "#201F1E";
                definition.Text = "Заголовок";
                definition.FontSize = 28;
                definition.Bold = true;
                definition.Padding = 4;
                break;
        }
    }

    private void ChangeKind(VisualViewModel visual, VisualKind kind)
    {
        var definition = visual.Definition;
        var wasSlicer = definition.Kind == VisualKind.Slicer;
        definition.Kind = kind;
        definition.SelectedValues.Clear();
        if (kind is VisualKind.Scatter or VisualKind.Card or VisualKind.Slicer)
            AutoFill(definition, Model.GetTable(definition.Table), keepTable: true);

        var index = Visuals.IndexOf(visual);
        visual.PropertyChanged -= OnVisualPropertyChanged;
        var replacement = Create(definition);
        replacement.PropertyChanged += OnVisualPropertyChanged;
        Visuals[index] = replacement;
        SelectedVisual = replacement;
        replacement.OnModelChanged();
        if (wasSlicer)
            RefreshAll(replacement);
    }

    private VisualViewModel AddVisual(VisualDefinition definition)
    {
        var visual = Create(definition);
        visual.PropertyChanged += OnVisualPropertyChanged;
        Visuals.Add(visual);
        visual.OnModelChanged();
        return visual;
    }

    private VisualViewModel Create(VisualDefinition definition) => definition.Kind switch
    {
        VisualKind.Card => new CardVisualViewModel(definition, this),
        VisualKind.Table => new TableVisualViewModel(definition, this),
        VisualKind.Matrix => new MatrixVisualViewModel(definition, this),
        VisualKind.Slicer => new SlicerVisualViewModel(definition, this),
        VisualKind.Image => new ImageVisualViewModel(definition, this),
        VisualKind.Shape or VisualKind.Text or VisualKind.Button => new DesignVisualViewModel(definition, this),
        _ => new ChartVisualViewModel(definition, this),
    };

    private void OnVisualPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VisualViewModel.X) or nameof(VisualViewModel.Y)
            or nameof(VisualViewModel.Width) or nameof(VisualViewModel.Height))
            UpdateBoardSize();
    }

    /// <summary>Холст растёт вслед за визуалами, но не меньше размера страницы.</summary>
    private void UpdateBoardSize()
    {
        var gap = (double)Gap;
        var width = PageWidth < 320 ? 1280 : (double)PageWidth;
        var height = PageHeight < 240 ? 760 : (double)PageHeight;
        BoardWidth = Math.Max(width, Visuals.Select(v => v.X + v.Width + gap).DefaultIfEmpty(0).Max());
        BoardHeight = Math.Max(height, Visuals.Select(v => v.Y + v.Height + gap).DefaultIfEmpty(0).Max());
    }

    partial void OnPageBackgroundChanged(string? value)
    {
        if (!_syncPage && SelectedPage is not null)
            SelectedPage.Background = value;
    }

    partial void OnPageWidthChanged(decimal value)
    {
        if (!_syncPage && SelectedPage is not null)
            SelectedPage.CanvasWidth = (double)value;
        UpdateBoardSize();
    }

    partial void OnPageHeightChanged(decimal value)
    {
        if (!_syncPage && SelectedPage is not null)
            SelectedPage.CanvasHeight = (double)value;
        UpdateBoardSize();
    }

    partial void OnGridStepChanged(decimal value)
    {
        if (!_syncPage && SelectedPage is not null)
            SelectedPage.GridStep = (double)value;
    }

    partial void OnGapChanged(decimal value)
    {
        if (!_syncPage && SelectedPage is not null)
            SelectedPage.Gap = (double)value;
        UpdateBoardSize();
    }

    private void LoadPageChrome(ReportPageItem page)
    {
        _syncPage = true;
        PageBackground = page.Background;
        PageImage = page.BackgroundImage;
        PageImageStretch = Labels.Find(page.BackgroundImageStretch);
        PageWidth = page.CanvasWidth <= 0 ? 1280 : (decimal)page.CanvasWidth;
        PageHeight = page.CanvasHeight <= 0 ? 760 : (decimal)page.CanvasHeight;
        GridStep = page.GridStep <= 0 ? 10 : (decimal)page.GridStep;
        Gap = page.Gap <= 0 ? 20 : (decimal)page.Gap;
        _syncPage = false;
        UpdateBoardSize();
    }

    public void GoToPage(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;
        var page = Pages.FirstOrDefault(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (page is not null)
            SelectPage(page);
    }

    public async Task NavigateFromButtonAsync(string? name)
    {
        var page = Pages.FirstOrDefault(p => string.Equals(p.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (page is null)
        {
            await _dialogs.ShowMessageAsync("Переход на страницу", "Страница не найдена. Проверьте действие кнопки.");
            return;
        }
        if (page == SelectedPage)
        {
            await _dialogs.ShowMessageAsync("Текущая страница", $"Страница «{page.Name}» уже выбрана.");
            return;
        }
        SelectPage(page);
    }

    public void ApplyBookmarkByName(string? name)
    {
        var item = Bookmarks.FirstOrDefault(b => string.Equals(b.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (item is not null)
            ApplyBookmark(item);
    }

    public async Task OpenUrlAsync(string? address)
    {
        if (!Uri.TryCreate(address?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(uri.Host))
        {
            await _dialogs.ShowMessageAsync("Открыть ссылку", "Укажите полный адрес сайта, начинающийся с http:// или https://.");
            return;
        }
        try
        {
            var normalized = new UriBuilder(uri) { Host = uri.IdnHost }.Uri;
            if (!await _dialogs.OpenUriAsync(normalized))
                await _dialogs.ShowMessageAsync("Открыть ссылку", "Не удалось запустить браузер по умолчанию.");
        }
        catch (Exception e) { await _dialogs.ShowMessageAsync("Открыть ссылку", e.Message); }
    }

    [RelayCommand]
    private void SetPageBackground(string? hex) =>
        PageBackground = string.IsNullOrWhiteSpace(hex) ? null : hex;

    [RelayCommand]
    private void AlignLeft()
    {
        if (SelectedVisual is { } visual)
            visual.X = (double)Gap;
    }

    [RelayCommand]
    private void AlignTop()
    {
        if (SelectedVisual is { } visual)
            visual.Y = (double)Gap;
    }

    [RelayCommand]
    private void AlignCenter()
    {
        if (SelectedVisual is { } visual)
            visual.X = Math.Max(0, ((double)PageWidth - visual.Width) / 2);
    }

    private static (double Width, double Height) DefaultSize(VisualKind kind) => kind switch
    {
        VisualKind.Card => (240, 140),
        VisualKind.Slicer => (240, 300),
        VisualKind.Table or VisualKind.Matrix => (500, 300),
        VisualKind.Shape => (200, 120),
        VisualKind.Text => (320, 72),
        VisualKind.Button => (180, 48),
        VisualKind.Image => (420, 280),
        _ => (460, 300),
    };

    /// <summary>Ищет свободное место слева направо, сверху вниз.</summary>
    private (double X, double Y) FindFreeSpot(double width, double height)
    {
        var gap = (double)Gap;
        var step = SnapStep;
        for (var y = gap; y < 10000; y += step)
        {
            for (var x = gap; x + width <= Math.Max(BoardWidth, (double)PageWidth) - gap; x += step)
            {
                var overlaps = Visuals.Any(v =>
                    x < v.X + v.Width + step && x + width + step > v.X &&
                    y < v.Y + v.Height + step && y + height + step > v.Y);
                if (!overlaps)
                    return (x, y);
            }
        }
        return (gap, BoardHeight);
    }

    /// <summary>Подбирает поля для нового визуала, чтобы он сразу что-то показывал.</summary>
    private static void AutoFill(VisualDefinition definition, DataTable? table, bool keepTable = false)
    {
        if (table is null || definition.Kind is VisualKind.Shape or VisualKind.Text or VisualKind.Button or VisualKind.Image)
            return;
        if (!keepTable || definition.Table is null)
            definition.Table = table.TableName;

        var columns = table.Columns.Cast<DataColumn>().ToList();
        var numeric = columns.Where(TypeInference.IsNumeric).Where(c => !LooksLikeId(c.ColumnName)).ToList();
        var dates = columns.Where(c => c.DataType == typeof(DateTime)).ToList();
        var texts = columns.Where(c => c.DataType == typeof(string))
            .OrderBy(c => table.Rows.Cast<DataRow>().Take(2000).Select(r => r[c]).Distinct().Count())
            .ToList();

        definition.ValueFields.Clear();
        switch (definition.Kind)
        {
            case VisualKind.Card:
                definition.CategoryField = null;
                if (numeric.Count > 0) definition.ValueFields.Add(numeric[^1].ColumnName);
                break;
            case VisualKind.Slicer:
                definition.CategoryField = texts.FirstOrDefault()?.ColumnName;
                break;
            case VisualKind.Scatter:
                definition.CategoryField = numeric.FirstOrDefault()?.ColumnName;
                if (numeric.Count > 1) definition.ValueFields.Add(numeric[^1].ColumnName);
                break;
            case VisualKind.Line or VisualKind.Area:
                definition.CategoryField = (dates.FirstOrDefault() ?? texts.FirstOrDefault())?.ColumnName;
                if (numeric.Count > 0) definition.ValueFields.Add(numeric[^1].ColumnName);
                break;
            case VisualKind.Table:
                definition.CategoryField = null;
                definition.ColumnField = null;
                break;
            case VisualKind.Matrix:
                definition.CategoryField = texts.ElementAtOrDefault(0)?.ColumnName;
                definition.ColumnField = texts.ElementAtOrDefault(1)?.ColumnName
                    ?? dates.FirstOrDefault()?.ColumnName
                    ?? texts.ElementAtOrDefault(0)?.ColumnName;
                if (numeric.Count > 0) definition.ValueFields.Add(numeric[^1].ColumnName);
                break;
            default:
                definition.CategoryField = (texts.FirstOrDefault() ?? dates.FirstOrDefault())?.ColumnName;
                if (numeric.Count > 0) definition.ValueFields.Add(numeric[^1].ColumnName);
                break;
        }
    }

    private static bool LooksLikeId(string name) =>
        name.Equals("id", StringComparison.OrdinalIgnoreCase) || name.EndsWith("Id", StringComparison.Ordinal)
        || name.EndsWith("_id", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Код", StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void AddFilter()
    {
        FilterError = null;
        var table = Model.GetTable(FilterTable);
        if (table is null || FilterColumn is null)
            return;
        var definition = new FilterDefinition
        {
            Table = table.TableName,
            Column = FilterColumn,
            Operator = SelectedOperator.Value,
            Value = FilterNeedsValue ? FilterValue : null,
        };
        try
        {
            QueryEngine.BuildPredicate(table, definition);
        }
        catch (InvalidOperationException e)
        {
            FilterError = e.Message;
            return;
        }
        Filters.Add(new FilterItemViewModel(definition, RemoveFilter));
        FilterValue = null;
        OnPropertyChanged(nameof(HasFilters));
        RefreshAll();
    }

    private void RemoveFilter(FilterItemViewModel item)
    {
        Filters.Remove(item);
        OnPropertyChanged(nameof(HasFilters));
        RefreshAll();
    }

    public async Task ExportPngAsync(string path)
    {
        SelectedVisual = null;
        if (ExportBoard is not null)
            await ExportBoard(path);
    }

    public List<VisualDefinition> GetVisualDefinitions() => Visuals.Select(v => v.Definition).ToList();

    public List<FilterDefinition> GetFilterDefinitions() => Filters.Select(f => f.Definition).ToList();

    /// <summary>Снимок всех страниц для сохранения в .pbm.</summary>
    public List<ReportPage> GetPages()
    {
        FlushSelectedPage();
        return Pages.Select(p => new ReportPage
        {
            Name = p.Name,
            Visuals = p.Visuals.Select(CloneVisual).ToList(),
            Filters = p.Filters.Select(CloneFilter).ToList(),
            Background = p.Background,
            BackgroundImage = p.BackgroundImage,
            BackgroundImageStretch = p.BackgroundImageStretch,
            CanvasWidth = p.CanvasWidth,
            CanvasHeight = p.CanvasHeight,
            GridStep = p.GridStep,
            Gap = p.Gap,
        }).ToList();
    }

    public void Clear()
    {
        SelectedVisual = null;
        foreach (var visual in Visuals)
            visual.PropertyChanged -= OnVisualPropertyChanged;
        Visuals.Clear();
        Filters.Clear();
        OnPropertyChanged(nameof(HasFilters));
        Pages.Clear();
        SelectedPage = null;
        Bookmarks.Clear();
        OnPropertyChanged(nameof(HasBookmarks));
        EnsureDefaultPage();
    }

    public void Load(IEnumerable<VisualDefinition> visuals, IEnumerable<FilterDefinition> filters)
    {
        LoadPages([new ReportPage { Name = "Страница 1", Visuals = visuals.ToList(), Filters = filters.ToList() }]);
    }

    public void LoadPages(IEnumerable<ReportPage> pages)
    {
        SelectedVisual = null;
        foreach (var visual in Visuals)
            visual.PropertyChanged -= OnVisualPropertyChanged;
        Visuals.Clear();
        Filters.Clear();
        Pages.Clear();
        SelectedPage = null;

        var list = pages.ToList();
        if (list.Count == 0)
            list.Add(new ReportPage { Name = "Страница 1" });

        foreach (var page in list)
        {
            Pages.Add(new ReportPageItem(page.Name, p => NavigateFromButtonAsync(p.Name))
            {
                Visuals = page.Visuals.Select(CloneVisual).ToList(),
                Filters = page.Filters.Select(CloneFilter).ToList(),
                Background = page.Background,
                BackgroundImage = page.BackgroundImage,
                BackgroundImageStretch = page.BackgroundImageStretch,
                CanvasWidth = page.CanvasWidth <= 0 ? 1280 : page.CanvasWidth,
                CanvasHeight = page.CanvasHeight <= 0 ? 760 : page.CanvasHeight,
                GridStep = page.GridStep <= 0 ? 10 : page.GridStep,
                Gap = page.Gap <= 0 ? 20 : page.Gap,
            });
        }

        SelectPage(Pages[0]);
    }

    private void EnsureDefaultPage()
    {
        if (Pages.Count > 0)
            return;
        var page = new ReportPageItem("Страница 1", p => NavigateFromButtonAsync(p.Name));
        Pages.Add(page);
        SelectedPage = page;
        page.IsSelected = true;
        LoadPageChrome(page);
    }

    private void FlushSelectedPage()
    {
        if (SelectedPage is null)
            return;
        SelectedPage.Visuals = GetVisualDefinitions();
        SelectedPage.Filters = GetFilterDefinitions();
    }

    private void SelectPage(ReportPageItem page)
    {
        if (SelectedPage == page && Visuals.Count == page.Visuals.Count)
        {
            // Уже активна при первичной загрузке через SelectPage после создания — всё равно загрузим.
        }

        if (SelectedPage is not null && SelectedPage != page)
            FlushSelectedPage();

        if (SelectedPage is not null)
            SelectedPage.IsSelected = false;
        SelectedPage = page;
        page.IsSelected = true;

        SelectedVisual = null;
        foreach (var visual in Visuals)
            visual.PropertyChanged -= OnVisualPropertyChanged;
        Visuals.Clear();
        Filters.Clear();

        foreach (var filter in page.Filters)
            Filters.Add(new FilterItemViewModel(filter, RemoveFilter));
        OnPropertyChanged(nameof(HasFilters));

        foreach (var definition in page.Visuals)
        {
            var visual = Create(definition);
            visual.PropertyChanged += OnVisualPropertyChanged;
            Visuals.Add(visual);
        }
        foreach (var visual in Visuals)
            visual.OnModelChanged();
        LoadPageChrome(page);
    }

    [RelayCommand]
    private void AddPage()
    {
        FlushSelectedPage();
        var name = $"Страница {Pages.Count + 1}";
        var page = new ReportPageItem(name, p => NavigateFromButtonAsync(p.Name));
        Pages.Add(page);
        OnPropertyChanged(nameof(CanDeletePage));
        SelectPage(page);
    }

    [RelayCommand]
    private async Task RenamePageAsync()
    {
        if (SelectedPage is null)
            return;
        var name = await _dialogs.PromptAsync("Переименовать страницу", "Название страницы", SelectedPage.Name);
        if (string.IsNullOrWhiteSpace(name))
            return;
        SelectedPage.Name = name.Trim();
    }

    [RelayCommand]
    private async Task DeletePageAsync()
    {
        if (SelectedPage is null || Pages.Count <= 1)
            return;
        if (!await _dialogs.ConfirmAsync("Удалить страницу",
                $"Удалить «{SelectedPage.Name}» вместе с визуалами?"))
            return;
        var index = Pages.IndexOf(SelectedPage);
        Pages.Remove(SelectedPage);
        OnPropertyChanged(nameof(CanDeletePage));
        SelectedPage = null;
        SelectPage(Pages[Math.Clamp(index, 0, Pages.Count - 1)]);
    }

    [RelayCommand]
    public void ResetSlicers()
    {
        foreach (var page in Pages)
        {
            foreach (var visual in page.Visuals.Where(v => v.Kind == VisualKind.Slicer))
                visual.SelectedValues.Clear();
        }
        foreach (var slicer in Visuals.OfType<SlicerVisualViewModel>())
            slicer.ClearSelection();
        FlushSelectedPage();
    }

    [RelayCommand]
    private async Task AddBookmarkAsync()
    {
        FlushSelectedPage();
        var name = await _dialogs.PromptAsync("Закладка", "Название закладки",
            $"Закладка {Bookmarks.Count + 1}");
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (Bookmarks.Any(b => b.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            await _dialogs.ShowMessageAsync("Закладка", "Закладка с таким названием уже существует.");
            return;
        }
        var bookmark = new ReportBookmark
        {
            Name = name.Trim(),
            CaptureData = BookmarkCaptureData,
            CaptureDisplay = BookmarkCaptureDisplay,
            CaptureCurrentPage = BookmarkCaptureCurrentPage,
            SelectedVisualsOnly = BookmarkSelectedVisualsOnly,
        };
        if (!CaptureBookmarkState(bookmark))
        {
            await _dialogs.ShowMessageAsync("Закладка", "Отметьте объекты в панели «Объекты страницы» или выключите «Только отмеченные объекты».");
            return;
        }
        Bookmarks.Add(BookmarkItem(bookmark));
        OnPropertyChanged(nameof(HasBookmarks));
    }

    private ReportBookmarkItem BookmarkItem(ReportBookmark bookmark) =>
        new(bookmark, ApplyBookmark, RemoveBookmark, UpdateBookmarkAsync, RenameBookmarkAsync);

    private bool CaptureBookmarkState(ReportBookmark bookmark)
    {
        FlushSelectedPage();
        var targets = Visuals.Where(v => !bookmark.SelectedVisualsOnly || v.IsBookmarkTarget).ToList();
        if (bookmark.SelectedVisualsOnly && targets.Count == 0)
            targets = Visuals.Where(v => bookmark.VisualIds?.Contains(v.Definition.Id) == true).ToList();
        if (bookmark.SelectedVisualsOnly && targets.Count == 0)
            return false;
        bookmark.PageName = SelectedPage?.Name;
        bookmark.VisualIds = targets.Select(v => v.Definition.Id).ToList();
        bookmark.Visuals = targets.Select(v => new BookmarkVisualState { VisualId = v.Definition.Id, IsVisible = v.IsVisible }).ToList();
        bookmark.Slicers = targets.Where(v => v.Kind == VisualKind.Slicer).Select(v => new SlicerBookmarkState
        { VisualId = v.Definition.Id, SelectedValues = [..v.Definition.SelectedValues] }).ToList();
        // Page filters are page-wide and must not overwrite unrelated objects in selected-only bookmarks.
        bookmark.PageFilters = bookmark.SelectedVisualsOnly ? null : GetFilterDefinitions().Select(CloneFilter).ToList();
        return true;
    }

    private async Task UpdateBookmarkAsync(ReportBookmarkItem item)
    {
        if (!CaptureBookmarkState(item.Bookmark))
            await _dialogs.ShowMessageAsync("Обновить закладку", "Нет отмеченных объектов на текущей странице.");
        item.NotifyChanged();
    }

    private async Task RenameBookmarkAsync(ReportBookmarkItem item)
    {
        var name = await _dialogs.PromptAsync("Переименовать закладку", "Название закладки", item.Name);
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == item.Name) return;
        name = name.Trim();
        if (Bookmarks.Any(b => b != item && b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            await _dialogs.ShowMessageAsync("Закладка", "Закладка с таким названием уже существует.");
            return;
        }
        FlushSelectedPage();
        var old = item.Name;
        foreach (var visual in Pages.SelectMany(p => p.Visuals).Concat(Visuals.Select(v => v.Definition)))
            if (visual.Action == DesignAction.ApplyBookmark && visual.ActionTarget == old) visual.ActionTarget = name;
        foreach (var visual in Visuals.Where(v => v.Action.Value == DesignAction.ApplyBookmark && v.ActionTarget == old))
            visual.ActionTarget = name;
        item.Bookmark.Name = name;
        item.NotifyChanged();
    }

    private void ApplyBookmark(ReportBookmarkItem item)
    {
        FlushSelectedPage();
        var bookmark = item.Bookmark;
        if (bookmark.CaptureCurrentPage && bookmark.PageName is { } pageName)
        {
            var page = Pages.FirstOrDefault(p => string.Equals(p.Name, pageName, StringComparison.OrdinalIgnoreCase));
            if (page is not null && page != SelectedPage)
                SelectPage(page);
        }

        var states = bookmark.Slicers.ToDictionary(s => s.VisualId, s => s.SelectedValues, StringComparer.OrdinalIgnoreCase);
        var display = bookmark.Visuals.ToDictionary(v => v.VisualId, v => v.IsVisible, StringComparer.OrdinalIgnoreCase);
        foreach (var page in Pages)
        {
            if (bookmark.CaptureData && bookmark.PageFilters is not null && page.Name == bookmark.PageName)
                page.Filters = bookmark.PageFilters.Select(CloneFilter).ToList();
            foreach (var visual in page.Visuals)
            {
                if (bookmark.CaptureDisplay && display.TryGetValue(visual.Id, out var visible)) visual.IsVisible = visible;
                if (bookmark.CaptureData && visual.Kind == VisualKind.Slicer &&
                    (bookmark.VisualIds is null || bookmark.VisualIds.Contains(visual.Id)))
                {
                    visual.SelectedValues.Clear();
                    if (states.TryGetValue(visual.Id, out var values)) visual.SelectedValues.AddRange(values);
                }
            }
        }

        // Перезагрузить текущую страницу, чтобы срезы подхватили SelectedValues.
        if (SelectedPage is not null)
        {
            var current = SelectedPage;
            SelectedPage = null;
            SelectPage(current);
        }
    }

    private void RemoveBookmark(ReportBookmarkItem item)
    {
        Bookmarks.Remove(item);
        OnPropertyChanged(nameof(HasBookmarks));
    }

    public List<ReportBookmark> GetBookmarks() =>
        Bookmarks.Select(b => new ReportBookmark
        {
            Name = b.Bookmark.Name,
            PageName = b.Bookmark.PageName,
            CaptureData = b.Bookmark.CaptureData,
            CaptureDisplay = b.Bookmark.CaptureDisplay,
            CaptureCurrentPage = b.Bookmark.CaptureCurrentPage,
            SelectedVisualsOnly = b.Bookmark.SelectedVisualsOnly,
            VisualIds = b.Bookmark.VisualIds is null ? null : [..b.Bookmark.VisualIds],
            Visuals = b.Bookmark.Visuals.Select(v => new BookmarkVisualState { VisualId = v.VisualId, IsVisible = v.IsVisible }).ToList(),
            PageFilters = b.Bookmark.PageFilters?.Select(CloneFilter).ToList(),
            Slicers = b.Bookmark.Slicers.Select(s => new SlicerBookmarkState
            {
                VisualId = s.VisualId,
                SelectedValues = [..s.SelectedValues],
            }).ToList(),
        }).ToList();

    public void LoadBookmarks(IEnumerable<ReportBookmark> bookmarks)
    {
        Bookmarks.Clear();
        foreach (var bookmark in bookmarks)
            Bookmarks.Add(BookmarkItem(bookmark));
        OnPropertyChanged(nameof(HasBookmarks));
    }

    private static VisualDefinition CloneVisual(VisualDefinition v) => v.Clone();

    private static FilterDefinition CloneFilter(FilterDefinition f) => new()
    {
        Table = f.Table,
        Column = f.Column,
        Operator = f.Operator,
        Value = f.Value,
        Values = [..f.Values],
    };
}
