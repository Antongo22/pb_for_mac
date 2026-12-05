using Avalonia.Media;

namespace PbForMac.Models;

/// <summary>Элемент выпадающего списка: значение перечисления и его русская подпись.</summary>
public sealed record Option<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Русские подписи для перечислений модели.</summary>
public static class Labels
{
    public static readonly IReadOnlyList<Option<ColumnType>> ColumnTypes =
    [
        new(ColumnType.Text, "Текст"),
        new(ColumnType.Integer, "Целое число"),
        new(ColumnType.Decimal, "Десятичное число"),
        new(ColumnType.Date, "Дата"),
        new(ColumnType.Boolean, "Логический"),
    ];

    public static readonly IReadOnlyList<Option<Aggregation>> Aggregations =
    [
        new(Aggregation.Sum, "Сумма"),
        new(Aggregation.Average, "Среднее"),
        new(Aggregation.Count, "Количество"),
        new(Aggregation.DistinctCount, "Кол-во уникальных"),
        new(Aggregation.Min, "Минимум"),
        new(Aggregation.Max, "Максимум"),
    ];

    public static readonly IReadOnlyList<Option<DateGranularity>> DateGranularities =
    [
        new(DateGranularity.Day, "День"),
        new(DateGranularity.Month, "Месяц"),
        new(DateGranularity.Quarter, "Квартал"),
        new(DateGranularity.Year, "Год"),
    ];

    public static readonly IReadOnlyList<Option<FilterOperator>> FilterOperators =
    [
        new(FilterOperator.Equals, "равно"),
        new(FilterOperator.NotEquals, "не равно"),
        new(FilterOperator.GreaterThan, "больше"),
        new(FilterOperator.GreaterOrEqual, "больше или равно"),
        new(FilterOperator.LessThan, "меньше"),
        new(FilterOperator.LessOrEqual, "меньше или равно"),
        new(FilterOperator.Contains, "содержит"),
        new(FilterOperator.NotContains, "не содержит"),
        new(FilterOperator.StartsWith, "начинается с"),
        new(FilterOperator.IsEmpty, "пусто"),
        new(FilterOperator.IsNotEmpty, "не пусто"),
    ];

    public static readonly IReadOnlyList<Option<JoinKind>> JoinKinds =
    [
        new(JoinKind.Left, "Левое (все из текущей)"),
        new(JoinKind.Inner, "Внутреннее (только совпадения)"),
        new(JoinKind.Full, "Полное (все строки)"),
    ];

    public static readonly IReadOnlyList<Option<RelationshipCardinality>> Cardinalities =
    [
        new(RelationshipCardinality.ManyToOne, "Многие к одному (*:1)"),
        new(RelationshipCardinality.OneToOne, "Один к одному (1:1)"),
    ];

    public static readonly IReadOnlyList<Option<FilterDirection>> FilterDirections =
    [
        new(FilterDirection.ToFrom, "Один → многие"),
        new(FilterDirection.Both, "Оба направления"),
    ];

    public static readonly IReadOnlyList<Option<VisualKind>> VisualKinds =
    [
        new(VisualKind.Column, "Гистограмма"),
        new(VisualKind.Bar, "Линейчатая"),
        new(VisualKind.Line, "График"),
        new(VisualKind.Area, "С областями"),
        new(VisualKind.Pie, "Круговая"),
        new(VisualKind.Scatter, "Точечная"),
        new(VisualKind.Card, "Карточка"),
        new(VisualKind.Table, "Таблица"),
        new(VisualKind.Matrix, "Матрица"),
        new(VisualKind.Slicer, "Срез"),
        new(VisualKind.Shape, "Фигура"),
        new(VisualKind.Text, "Текст"),
        new(VisualKind.Button, "Кнопка"),
        new(VisualKind.Image, "Изображение / GIF"),
    ];

    public static readonly IReadOnlyList<Option<ShapeKind>> Shapes =
    [
        new(ShapeKind.Rectangle, "Прямоугольник"),
        new(ShapeKind.Rounded, "Скруглённый"),
        new(ShapeKind.Ellipse, "Эллипс"),
        new(ShapeKind.Triangle, "Треугольник"),
        new(ShapeKind.Line, "Линия"),
    ];

    public static readonly IReadOnlyList<Option<DesignAlign>> Alignments =
    [
        new(DesignAlign.Left, "Слева"),
        new(DesignAlign.Center, "По центру"),
        new(DesignAlign.Right, "Справа"),
    ];

    public static readonly IReadOnlyList<Option<DesignAction>> DesignActions =
    [
        new(DesignAction.None, "Без действия"),
        new(DesignAction.GoToPage, "Перейти на страницу"),
        new(DesignAction.ApplyBookmark, "Применить закладку"),
        new(DesignAction.ResetSlicers, "Сбросить срезы"),
        new(DesignAction.OpenUrl, "Открыть ссылку"),
    ];

    public static readonly IReadOnlyList<Option<Stretch>> ImageStretches =
    [
        new(Stretch.Uniform, "Вписать целиком"),
        new(Stretch.UniformToFill, "Заполнить с обрезкой"),
        new(Stretch.Fill, "Растянуть"),
    ];

    public static string Of<T>(T value) where T : struct, Enum => Find(value).Label;

    public static Option<T> Find<T>(T value) where T : struct, Enum
    {
        var list = value switch
        {
            ColumnType => (IEnumerable<Option<T>>)ColumnTypes,
            Aggregation => (IEnumerable<Option<T>>)Aggregations,
            DateGranularity => (IEnumerable<Option<T>>)DateGranularities,
            FilterOperator => (IEnumerable<Option<T>>)FilterOperators,
            JoinKind => (IEnumerable<Option<T>>)JoinKinds,
            RelationshipCardinality => (IEnumerable<Option<T>>)Cardinalities,
            FilterDirection => (IEnumerable<Option<T>>)FilterDirections,
            VisualKind => (IEnumerable<Option<T>>)VisualKinds,
            ShapeKind => (IEnumerable<Option<T>>)Shapes,
            DesignAlign => (IEnumerable<Option<T>>)Alignments,
            DesignAction => (IEnumerable<Option<T>>)DesignActions,
            Stretch => (IEnumerable<Option<T>>)ImageStretches,
            _ => [],
        };
        return list.FirstOrDefault(o => EqualityComparer<T>.Default.Equals(o.Value, value))
               ?? new Option<T>(value, value.ToString());
    }

    public static bool OperatorNeedsValue(FilterOperator op) =>
        op is not (FilterOperator.IsEmpty or FilterOperator.IsNotEmpty);

    public static string Describe(FilterDefinition f) => f.Operator switch
    {
        FilterOperator.In => $"{f.Column} ∈ {{{string.Join(", ", f.Values)}}}",
        _ when !OperatorNeedsValue(f.Operator) => $"{f.Column} {Of(f.Operator)}",
        _ => $"{f.Column} {Of(f.Operator)} «{f.Value}»",
    };
}
