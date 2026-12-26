using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Markup;

namespace UILibrary.Wpf.Tests;

public class DocsTests
{
    internal static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "UILibrary.slnx"))) folder = folder.Parent!;
        return folder.FullName;
    }

    private static IEnumerable<string> Pages => Directory.EnumerateFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories).Append(Path.Combine(Root, "README.md"));
    private static string WithoutCode(string page) => Regex.Replace(page.ReplaceLineEndings("\n"), "```.*?```", "", RegexOptions.Singleline);
    // The way GitHub makes the anchor of a heading.
    private static HashSet<string> Anchors(string file) => [.. Regex.Matches(WithoutCode(File.ReadAllText(file)), "^#+ (.+)$", RegexOptions.Multiline)
        .Select(m => Regex.Replace(m.Groups[1].Value.Trim().ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-'))];

    [Fact]
    public void Every_link_leads_somewhere()
    {
        var broken = new List<string>();
        foreach (var page in Pages)
            foreach (Match link in Regex.Matches(Regex.Replace(WithoutCode(File.ReadAllText(page)), "`[^`\n]*`", "x"), @"\]\(([^)\s]+)\)"))
            {
                var target = link.Groups[1].Value;
                if (target.Contains("://")) continue;
                var parts = target.Split('#');
                var file = parts[0] == "" ? page : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, parts[0]));
                if (!File.Exists(file) || parts.Length > 1 && !Anchors(file).Contains(parts[1])) broken.Add($"{Path.GetRelativePath(Root, page)}: {target}");
            }
        Assert.Empty(broken);
    }

    [Fact]
    public void Every_guide_is_in_the_index()
    {
        var index = File.ReadAllText(Path.Combine(Root, "docs", "README.md"));
        string[] missing = [.. Directory.EnumerateFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Path.Combine(Root, "docs"), f).Replace('\\', '/')).Where(f => f != "README.md" && !index.Contains($"({f})"))];
        Assert.Empty(missing);
    }

    [Fact]
    public void The_agents_name_only_what_exists()
    {
        // Words of the project file, of the Panel Wiring app and of WPF, which the documentation does not use.
        HashSet<string> others = ["TargetFramework", "PackageReference", "ProjectJson", "CommitEdits", "ListBox", "Grid", "Language",
            "PresentationTraceSources", "DataBindingSource", "AreRowDetailsFrozen"];
        var known = Regex.Matches(string.Join('\n', Pages.Where(p => Path.GetFileName(p) != "claude-agents.md").Select(File.ReadAllText)), @"\w+").Select(m => m.Value).ToHashSet();
        var gallery = Path.Combine(Root, "samples", "UILibrary.Gallery", "Pages");
        var missing = new List<string>();
        string[] files = [.. Directory.EnumerateFiles(Path.Combine(Root, "plugins", "uilibrary"), "*.md", SearchOption.AllDirectories)];
        Assert.NotEmpty(files);
        foreach (var file in files)
            foreach (var code in Regex.Matches(File.ReadAllText(file), "`([^`\n]+)`").Select(m => m.Groups[1].Value))
            {
                bool exists;
                if (code.StartsWith("LIB/")) exists = Path.Exists(Path.Combine(Root, code[4..]));
                else if (code.EndsWith(".md")) exists = File.Exists(Path.Combine(Root, "docs", code)) || File.Exists(Path.Combine(Root, "docs", "api", code));
                else if (code.EndsWith("Page.xaml")) exists = File.Exists(Path.Combine(gallery, code));
                else if (Regex.IsMatch(code, @"^(ui:)?[A-Z][a-z]\w*(\.\w+)*(\(.*\))?$")) exists = Regex.Matches(code.Split('(')[0].Replace("ui:", ""), @"\w+").All(m => known.Contains(m.Value) || others.Contains(m.Value));
                else continue;
                if (!exists) missing.Add($"{Path.GetRelativePath(Root, file)}: {code}");
            }
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_point_file_sample_works()
    {
        var samples = Pages.SelectMany(p => Regex.Matches(File.ReadAllText(p).ReplaceLineEndings("\n"), "```json\n(.*?)```", RegexOptions.Singleline)).ToList();
        Assert.NotEmpty(samples);
        foreach (var sample in samples) Assert.NotEmpty(Data.PointFile.Parse(sample.Groups[1].Value).CreateSource().Points);
    }

    [Fact]
    public void Every_xaml_sample_loads() => Wpf.Run(_ =>
    {
        var count = 0;
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Pdf.UiPdfViewer).TypeHandle); // the reader looks only in what is loaded
        foreach (var page in Pages)
            foreach (Match block in Regex.Matches(File.ReadAllText(page).ReplaceLineEndings("\n"), "```xml\n(.*?)```", RegexOptions.Singleline))
            {
                // Parts of App.xaml cannot stand alone, and only compiled XAML has a class and event handlers.
                var xaml = Regex.Replace(block.Groups[1].Value.Replace(" xmlns:pdf=\"urn:uilibrary:pdf\"", ""), """\s(x:Class|xmlns(:\w+)?|ui:UiPrintButton\.Printing)="[^"]*"| \.\.\.""", "");
                if (xaml.StartsWith("<Application") || xaml.StartsWith("<ResourceDictionary.")) continue;
                if (xaml.StartsWith("<ui:UiWindow")) xaml = xaml.Replace("<ui:UiWindow", "<ContentControl").Replace("</ui:UiWindow>", "</ContentControl>").Replace("Title=", "Tag=");
                // Samples may bind to an element that the page shows elsewhere.
                if (xaml.Contains("ElementName=Energy")) xaml = """<ui:UiRadialGauge x:Name="Energy" />""" + xaml;
                if (xaml.Contains("ElementName=DevicesPane")) xaml = """<ui:UiDockPane x:Name="DevicesPane" />""" + xaml;
                if (xaml.Contains("ElementName=Diagram")) xaml = """<ui:UiWiringDiagram x:Name="Diagram" />""" + xaml;
                try
                {
                    XamlReader.Parse($"""<StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:ui="urn:uilibrary:wpf" xmlns:pdf="urn:uilibrary:pdf">{xaml}</StackPanel>""");
                }
                catch (XamlParseException e) { Assert.Fail($"{Path.GetRelativePath(Root, page)}: {e.Message}\n{xaml}"); }
                count++;
            }
        Assert.True(count > 15, $"only {count} samples found");
    });
}
