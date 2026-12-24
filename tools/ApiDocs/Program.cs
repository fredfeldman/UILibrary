using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using UILibrary.Data;
using UILibrary.Pdf;
using UILibrary.Wpf.Theming;

namespace ApiDocs;

/// <summary>Writes one Markdown page for each namespace of the library, from its public types and their comments.</summary>
internal static class Program
{
    private static readonly Assembly[] Libraries = [typeof(ThemeManager).Assembly, typeof(PointSource).Assembly, typeof(UiPdfViewer).Assembly];
    private static readonly NullabilityInfoContext Nullability = new();
    private static readonly Dictionary<string, XElement> Comments = Libraries.SelectMany(l => XDocument.Load(Path.ChangeExtension(l.Location, ".xml"))
        .Descendants("member")).DistinctBy(m => (string)m.Attribute("name")!).ToDictionary(m => (string)m.Attribute("name")!);
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["Boolean"] = "bool", ["Byte"] = "byte", ["Int32"] = "int", ["Int64"] = "long", ["Double"] = "double", ["Decimal"] = "decimal",
        ["String"] = "string", ["Object"] = "object", ["Void"] = "void",
    };

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 1) { Console.Error.WriteLine("Give the folder to write to, such as docs/api."); return 1; }
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // registers pack:// without an Application
        Directory.CreateDirectory(args[0]);
        foreach (var space in Libraries.SelectMany(l => l.GetExportedTypes()).Where(t => t.Namespace!.StartsWith("UILibrary.") && !IsHidden(t)).GroupBy(t => t.Namespace!))
        {
            var page = new StringBuilder();
            page.AppendLine($"# {space.Key}").AppendLine().AppendLine("Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)").AppendLine();
            var types = space.OrderBy(NameOf, StringComparer.Ordinal).ToList();
            page.AppendLine("| Type | About |").AppendLine("|---|---|");
            foreach (var type in types) page.AppendLine($"| [`{NameOf(type)}`](#{Anchor(NameOf(type))}) | {Cell(FirstSentence(Summary("T:" + Key(type))))} |");
            foreach (var type in types) Write(page, type);
            File.WriteAllText(Path.Combine(args[0], FileOf(space.Key)), page.ToString().ReplaceLineEndings("\r\n"));
            Console.WriteLine($"{space.Key}: {types.Count} types");
        }
        return 0;
    }

    private static string FileOf(string space) => space[(space.LastIndexOf('.') + 1)..].ToLowerInvariant() + ".md";
    private static string Anchor(string name) => Regex.Replace(name.ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');
    private static bool IsHidden(MemberInfo member) => member.IsDefined(typeof(CompilerGeneratedAttribute)) || member.Name.Contains('<');
    private static string Key(Type type) => (type.FullName ?? type.Name).Replace('+', '.');

    private static void Write(StringBuilder page, Type type)
    {
        const BindingFlags own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        page.AppendLine().AppendLine($"## {NameOf(type)}").AppendLine();
        page.AppendLine($"`{Kind(type)}`").AppendLine();
        Paragraph(page, Summary("T:" + Key(type)));
        Paragraph(page, Text("T:" + Key(type), "remarks"));

        if (type.IsEnum)
        {
            Table(page, "Value", type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => ($"`{f.Name}`", Summary($"F:{Key(type)}.{f.Name}"))));
            return;
        }
        if (typeof(Delegate).IsAssignableFrom(type)) return;

        if (!IsStatic(type))
        {
            var constructors = type.GetConstructors().Where(c => c.GetParameters().Length > 0).Select(c =>
                ($"`{NameOf(type)}({Parameters(c)})`", Summary(MethodKey(c)) is { Length: > 0 } about ? about : string.Join(" ", c.GetParameters()
                    .Select(p => (p.Name, About: ParameterText(type, c, p))).Where(p => p.About != "").Select(p => $"`{p.Name}`: {p.About}"))));
            Table(page, "Constructor", constructors);
        }

        var properties = type.GetProperties(own).Where(p => p.GetMethod is { IsPublic: true } && !IsHidden(p) && p.Name != "EqualityContract").OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
        Table(page, "Property", "Type", properties.Select(p => ($"`{p.Name}`" + (p.GetMethod!.IsStatic ? " (static)" : ""), $"`{NameOf(p.PropertyType, Nullability.Create(p))}`", PropertyText(type, p) + Default(type, p))));

        // XAML properties that go on another element, such as ui:Field.Label.
        var attached = type.GetFields(own).Where(f => f.FieldType == typeof(DependencyProperty) && type.GetProperty(f.Name[..^8]) is null && type.GetMethod("Get" + f.Name[..^8]) is not null).ToList();
        Table(page, "Attached property", "Type", attached.Select(f => ($"`{type.Name}.{f.Name[..^8]}`", $"`{NameOf(((DependencyProperty)f.GetValue(null)!).PropertyType)}`",
            Summary($"F:{Key(type)}.{f.Name}") is { Length: > 0 } about ? about : type.GetMethod("Get" + f.Name[..^8]) is { } get ? Summary(MethodKey(get)) : "")));

        var skip = attached.SelectMany(f => new[] { "Get" + f.Name[..^8], "Set" + f.Name[..^8] }).ToHashSet();
        var record = type.GetMethod("<Clone>$") is not null;
        var methods = type.GetMethods(own).Where(m => !m.IsSpecialName && !IsHidden(m) && !skip.Contains(m.Name) && m.GetBaseDefinition().DeclaringType == type
            && !(record && m.Name is "Equals" or "Deconstruct") && m.Name != "InitializeComponent").OrderBy(m => m.Name, StringComparer.Ordinal);
        Table(page, "Method", methods.Select(m => ($"`{NameOf(m.ReturnType, m.ReturnType == typeof(void) ? null : Nullability.Create(m.ReturnParameter))} {m.Name}{Generic(m)}({Parameters(m)})`" + (m.IsStatic ? " (static)" : ""), Summary(MethodKey(m)))));

        Table(page, "Event", type.GetEvents(own).OrderBy(e => e.Name, StringComparer.Ordinal).Select(e => ($"`{e.Name}`", Summary($"E:{Key(type)}.{e.Name}"))));
        Table(page, "Constant or field", type.GetFields(own).Where(f => f.IsLiteral || f.FieldType != typeof(DependencyProperty) && f.FieldType != typeof(DependencyPropertyKey) && f.FieldType != typeof(RoutedEvent))
            .Select(f => ($"`{f.Name}`", (Summary($"F:{Key(type)}.{f.Name}") + (f.IsLiteral ? $" Value: `{Constant(f.GetRawConstantValue())}`." : "")).Trim())));
    }

    // A glyph is in a private range that only the icon font can show.
    private static object? Constant(object? value) => value is string { Length: 1 } s && s[0] >= 0xE000 ? $"U+{(int)s[0]:X4}" : value;

    private static bool IsStatic(Type type) => type is { IsAbstract: true, IsSealed: true };

    private static string Kind(Type type)
    {
        var record = type.GetMethod("<Clone>$") is not null || type.IsValueType && type.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;
        var kind = type.IsEnum ? "enum" : type.IsInterface ? "interface" : typeof(Delegate).IsAssignableFrom(type) ? "delegate" : type.IsValueType ? record ? "record struct" : "struct"
            : (IsStatic(type) ? "static " : type.IsAbstract ? "abstract " : type.IsSealed ? "sealed " : "") + (record ? "record" : "class");
        var text = $"{kind} {NameOf(type)}";
        if (type.IsClass && !IsStatic(type) && type.BaseType is { } parent && parent != typeof(object) && !typeof(Delegate).IsAssignableFrom(type)) text += " : " + NameOf(parent);
        return text;
    }

    private static string PropertyText(Type type, PropertyInfo property)
    {
        var about = Summary($"P:{Key(type)}.{property.Name}");
        if (about == "") about = Summary($"F:{Key(type)}.{property.Name}Property");
        // The comment of a record's property can be on the parameter it comes from.
        return about != "" ? about : Comments.GetValueOrDefault("T:" + Key(type))?.Elements("param").FirstOrDefault(p => (string?)p.Attribute("name") == property.Name) is { } param ? Plain(param) : "";
    }

    private static string ParameterText(Type type, MethodBase method, ParameterInfo parameter) =>
        new[] { MethodKey(method), "T:" + Key(type) }.Select(k => Comments.GetValueOrDefault(k)?.Elements("param").FirstOrDefault(p => (string?)p.Attribute("name") == parameter.Name))
            .FirstOrDefault(p => p is not null) is { } found ? Plain(found) : "";

    /// <summary>The value a XAML property has when it is not set, where it says something.</summary>
    private static string Default(Type type, PropertyInfo property)
    {
        if (type.GetField(property.Name + "Property", BindingFlags.Public | BindingFlags.Static) is not { } field || field.FieldType != typeof(DependencyProperty)) return "";
        RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        var text = ((DependencyProperty)field.GetValue(null)!).GetMetadata(type).DefaultValue switch
        {
            null or "" or false => null,
            double d when double.IsNaN(d) => "NaN",
            string s => $"\"{s}\"",
            bool or double or decimal or int or Enum or TimeSpan or DateTime => Convert.ToString(((DependencyProperty)field.GetValue(null)!).GetMetadata(type).DefaultValue, CultureInfo.InvariantCulture),
            SolidColorBrush b => b.Color.ToString(CultureInfo.InvariantCulture),
            IEnumerable => null,
            _ => null,
        };
        return text is null ? "" : $" Default: `{text}`.";
    }

    private static string Generic(MethodInfo method) => method.IsGenericMethod ? $"<{string.Join(", ", method.GetGenericArguments().Select(a => a.Name))}>" : "";

    private static string Parameters(MethodBase method) => string.Join(", ", method.GetParameters().Select(p =>
    {
        var text = (p.IsDefined(typeof(ParamArrayAttribute)) || p.IsDefined(typeof(ParamCollectionAttribute)) ? "params " : p.IsOut ? "out " : "")
            + $"{NameOf(p.ParameterType, Nullability.Create(p))} {p.Name}";
        return !p.HasDefaultValue ? text : text + " = " + p.DefaultValue switch { null => p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) is null ? "default" : "null",
            string s => $"\"{s}\"", bool b => b ? "true" : "false", int i when p.ParameterType.IsEnum => Enum.GetName(p.ParameterType, i)!, var other => Convert.ToString(other, CultureInfo.InvariantCulture)! };
    }));

    private static string NameOf(Type type) => NameOf(type, null);

    private static string NameOf(Type type, NullabilityInfo? info)
    {
        if (type.IsByRef) type = type.GetElementType()!;
        if (Nullable.GetUnderlyingType(type) is { } value) return NameOf(value) + "?";
        var optional = info is not null && !type.IsValueType && info.ReadState == NullabilityState.Nullable ? "?" : "";
        if (type.IsArray) return NameOf(type.GetElementType()!, info?.ElementType) + "[]" + optional;
        var name = Aliases.GetValueOrDefault(type.Name, type.Name);
        if (type.Name.StartsWith("ValueTuple`")) return "(" + string.Join(", ", type.GetGenericArguments().Select(NameOf)) + ")";
        if (type.IsGenericType)
        {
            var arguments = type.GetGenericArguments();
            name = name[..name.IndexOf('`')] + "<" + string.Join(", ", arguments.Select((a, i) => NameOf(a, info?.GenericTypeArguments.ElementAtOrDefault(i)))) + ">";
        }
        return (type is { IsNested: true, IsGenericParameter: false } ? NameOf(type.DeclaringType!) + "." : "") + name + optional;
    }

    // The way the compiler names a method in the comment file.
    private static string MethodKey(MethodBase method)
    {
        var parameters = method.GetParameters();
        var name = $"M:{Key(method.DeclaringType!)}.{(method.IsConstructor ? "#ctor" : method.Name)}" + (method.IsGenericMethod ? "``" + method.GetGenericArguments().Length : "");
        return parameters.Length == 0 ? name : $"{name}({string.Join(",", parameters.Select(p => KeyOf(p.ParameterType)))})";
    }

    private static string KeyOf(Type type) => type.IsByRef ? KeyOf(type.GetElementType()!) + "@"
        : type.IsArray ? KeyOf(type.GetElementType()!) + "[]"
        : type.IsGenericMethodParameter ? "``" + type.GenericParameterPosition : type.IsGenericParameter ? "`" + type.GenericParameterPosition
        : type.IsGenericType ? Regex.Replace(Key(type.GetGenericTypeDefinition()), @"`\d+$", "") + "{" + string.Join(",", type.GetGenericArguments().Select(KeyOf)) + "}"
        : Key(type);

    private static string Summary(string key) => Text(key, "summary");
    private static string Text(string key, string part) => Comments.GetValueOrDefault(key)?.Element(part) is { } found ? Plain(found) : "";

    private static string Plain(XElement element)
    {
        var text = string.Concat(element.Nodes().Select(n => n switch
        {
            XText t => t.Value.Replace("<", "&lt;").Replace("*", "\\*"),
            XElement { Name.LocalName: "see" or "seealso" or "paramref" or "typeparamref" } e => $"`{Reference(e)}`",
            XElement { Name.LocalName: "c" or "code" } e => $"`{e.Value}`",
            XElement e => " " + Plain(e) + " ",
            _ => "",
        }));
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static string Reference(XElement see)
    {
        if ((string?)(see.Attribute("langword") ?? see.Attribute("name")) is { } word) return word;
        var target = (string?)see.Attribute("cref") ?? see.Value;
        var kind = target.Length > 1 && target[1] == ':' ? target[0] : ' ';
        var name = Regex.Replace(target, @"^.:|\(.*$|`+\d+", "").Replace(".#ctor", "");
        var parts = name.Split('.');
        return kind is 'T' or ' ' ? parts[^1] : string.Join(".", parts[^2..]);
    }

    private static string FirstSentence(string text) => Regex.Match(text, @"^.*?[.!?](?=\s|$)") is { Success: true } first ? first.Value : text;
    private static string Cell(string text) => text.Replace("|", "\\|");
    private static void Paragraph(StringBuilder page, string text) { if (text != "") page.AppendLine(text).AppendLine(); }

    private static void Table(StringBuilder page, string heading, IEnumerable<(string Name, string About)> rows)
    {
        var list = rows.ToList();
        if (list.Count == 0) return;
        page.AppendLine($"| {heading} | About |").AppendLine("|---|---|");
        foreach (var (name, about) in list) page.AppendLine($"| {Cell(name)} | {Cell(about)} |");
        page.AppendLine();
    }

    private static void Table(StringBuilder page, string heading, string second, IEnumerable<(string Name, string Type, string About)> rows)
    {
        var list = rows.ToList();
        if (list.Count == 0) return;
        page.AppendLine($"| {heading} | {second} | About |").AppendLine("|---|---|---|");
        foreach (var (name, type, about) in list) page.AppendLine($"| {Cell(name)} | {Cell(type)} | {Cell(about.Trim())} |");
        page.AppendLine();
    }
}
