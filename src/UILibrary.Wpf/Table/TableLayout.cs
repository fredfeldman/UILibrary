using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Controls;

namespace UILibrary.Wpf.Table;

/// <summary>How a table looks: its columns, sorting, groups and filters, without the table itself.</summary>
internal sealed record TableLayout(IReadOnlyList<TableLayout.Column> Columns, IReadOnlyList<TableLayout.Sort> Sorts, IReadOnlyList<string> Groups, string Search, FilterGroup? Filter)
{
    public const double MaxWidth = 10_000;

    /// <summary>A column by its id. The columns are in the order on screen.</summary>
    public sealed record Column(string Id, DataGridLength Width, bool IsVisible, IReadOnlyList<string>? Values, FilterCondition? Condition);
    public sealed record Sort(string Path, bool IsDescending);
}

/// <summary>The layout a table has now, and the views that the user has named.</summary>
internal sealed record TableLayoutFile(TableLayout Current, IReadOnlyList<(string Name, TableLayout Layout)> Views, string? View)
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = 32,
    };

    public string Save() => JsonSerializer.Serialize(new FileDto(CurrentVersion, ToDto(Current), Views.Count == 0 ? null : [.. Views.Select(v => new ViewDto(v.Name, ToDto(v.Layout)))], View), Options);

    /// <exception cref="InvalidDataException">The text is not a layout.</exception>
    public static TableLayoutFile Load(string json)
    {
        FileDto? file;
        try { file = JsonSerializer.Deserialize<FileDto>(json, Options); }
        catch (JsonException e) { throw new InvalidDataException("The text is not a table layout: " + e.Message, e); }
        if (file is not { Version: not null, Layout: not null }) throw new InvalidDataException("The text is not a table layout.");
        if (file.Version != CurrentVersion) throw new InvalidDataException($"The table layout has version {file.Version}; this library reads version {CurrentVersion}.");
        // Someone may have edited the file, so a part that makes no sense is left out rather than refused.
        var views = (file.Views ?? []).Where(v => v is { Layout: not null } && !string.IsNullOrWhiteSpace(v.Name)).DistinctBy(v => v!.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => (v!.Name!, FromDto(v.Layout!))).ToList();
        return new(FromDto(file.Layout), views, views.Exists(v => v.Item1 == file.View) ? file.View : null);
    }

    private static LayoutDto ToDto(TableLayout layout) => new(
        [.. layout.Columns.Select(c => new ColumnDto(c.Id, c.Width.IsAbsolute || c.Width.IsStar ? Math.Round(c.Width.Value, 2) : null, c.Width.IsAbsolute ? null : c.Width.UnitType.ToString().ToLowerInvariant(),
            c.IsVisible ? null : true, c.Values?.ToArray(), c.Condition is { } rule ? ToDto(rule) : null))],
        layout.Sorts.Count == 0 ? null : [.. layout.Sorts.Select(s => new SortDto(s.Path, s.IsDescending ? true : null))],
        layout.Groups.Count == 0 ? null : [.. layout.Groups], layout.Search == "" ? null : layout.Search, layout.Filter is { } filter ? ToDto(filter) : null);

    private static TableLayout FromDto(LayoutDto dto)
    {
        var columns = new List<TableLayout.Column>();
        foreach (var column in dto.Columns ?? [])
        {
            if (column?.Id is not { Length: > 0 } id || columns.Exists(c => c.Id == id)) continue;
            var unit = Enum.TryParse<DataGridLengthUnitType>(column.Unit, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : DataGridLengthUnitType.Pixel;
            var width = unit is DataGridLengthUnitType.Pixel or DataGridLengthUnitType.Star
                ? column.Width is > 0 and var size ? new DataGridLength(Math.Min(size, TableLayout.MaxWidth), unit) : DataGridLength.Auto
                : new DataGridLength(1, unit);
            columns.Add(new(id, width, column.Hidden != true, column.Values?.OfType<string>().ToList(), column.Condition is { } rule ? FromDto(rule) as FilterCondition : null));
        }
        return new(columns, [.. (dto.Sort ?? []).Where(s => !string.IsNullOrEmpty(s?.Path)).Select(s => new TableLayout.Sort(s!.Path!, s.Descending == true))],
            [.. (dto.Group ?? []).OfType<string>()], dto.Search ?? "", dto.Filter is { } filter ? FromDto(filter) as FilterGroup : null);
    }

    private static RuleDto ToDto(FilterRule rule) => rule switch
    {
        FilterGroup group => new(null, null, null, null, group.Match.ToString().ToLowerInvariant(), [.. group.Rules.Select(ToDto)]),
        FilterCondition c => new(c.Column, JsonNamingPolicy.CamelCase.ConvertName(c.Operator.ToString()), ToJson(c.Value), ToJson(c.Second), null, null),
        _ => throw new InvalidOperationException(),
    };

    private static FilterRule? FromDto(RuleDto dto)
    {
        if (dto.Rules is not null)
            return new FilterGroup(string.Equals(dto.Match, nameof(FilterMatch.Any), StringComparison.OrdinalIgnoreCase) ? FilterMatch.Any : FilterMatch.All,
                [.. dto.Rules.OfType<RuleDto>().Select(FromDto).OfType<FilterRule>()]);
        return dto.Column is null || !Enum.TryParse<FilterOperator>(dto.Is, ignoreCase: true, out var filterOperator) || !Enum.IsDefined(filterOperator) ? null
            : new FilterCondition(dto.Column, filterOperator, FromJson(dto.Value), FromJson(dto.Second));
    }

    // A number stays a number and a date is written in the one way that every culture reads, so a layout works for users of other countries.
    private static JsonElement? ToJson(object? value) => value switch
    {
        null => null,
        bool or string => JsonSerializer.SerializeToElement(value),
        double number when !double.IsFinite(number) => null,
        float number when !float.IsFinite(number) => null,
        DateTime date => JsonSerializer.SerializeToElement(date.ToString(date.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)),
        DateOnly day => JsonSerializer.SerializeToElement(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        _ when CellEditor.IsNumber(value.GetType()) => JsonSerializer.SerializeToElement(value, value.GetType()),
        _ => JsonSerializer.SerializeToElement(Convert.ToString(value, CultureInfo.InvariantCulture)),
    };

    private static object? FromJson(JsonElement? value) => value?.ValueKind switch
    {
        JsonValueKind.String => value.Value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => value.Value.TryGetDecimal(out var exact) ? exact : value.Value.GetDouble(),
        _ => null,
    };

    private sealed record FileDto(int? Version, LayoutDto? Layout, ViewDto?[]? Views, string? View);
    private sealed record ViewDto(string? Name, LayoutDto? Layout);
    private sealed record LayoutDto(ColumnDto?[]? Columns, SortDto?[]? Sort, string?[]? Group, string? Search, RuleDto? Filter);
    private sealed record ColumnDto(string? Id, double? Width, string? Unit, bool? Hidden, string?[]? Values, RuleDto? Condition);
    private sealed record SortDto(string? Path, bool? Descending);
    private sealed record RuleDto(string? Column, string? Is, JsonElement? Value, JsonElement? Second, string? Match, RuleDto?[]? Rules);
}
