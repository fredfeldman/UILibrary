using System.IO;
using System.Text.RegularExpressions;

namespace UILibrary.Wpf.Tests;

/// <summary>The data of some companies' products belongs in the apps that use the library, and must not come back into it.</summary>
public class NamesTests
{
    // Written so that this file does not contain what it looks for.
    private static readonly Regex Names = new("dan[f]oss|al[s]mart", RegexOptions.IgnoreCase);
    private static readonly Regex Products = new(@"\bVL[T]\b|\bAS-(CX|XP|PS)\d|\bCDS?\d{3}\b|\bVZ[HFN]\d|\b(080G|027H|034G)\d|\bAK[-]SM|\bEKE \d|\bIC[A]D\b|\bIC[SM]\b|\bAK[SV] ?\d");
    private static readonly string[] Text = [".cs", ".xaml", ".md", ".csproj", ".props", ".targets", ".slnx", ".json", ".ps1", ".txt", ".csv", ".yml", ".html", ".gitignore", ""];
    private static readonly string[] Skipped = ["bin", "obj", "artifacts", "TestResults", "worktrees", ".git", ".vs"];

    [Theory]
    [InlineData("Dan" + "foss", true)]
    [InlineData("pipe-dan" + "foss-evr", true)]
    [InlineData("A CDS" + "303 drive", true)]
    [InlineData("AS-" + "CX06 Lite", true)]
    [InlineData("Siemens 3RT2016-1BB41", false)]
    [InlineData("CDS sensor", false)]
    public void The_search_finds_them(string text, bool found) => Assert.Equal(found, Names.IsMatch(text) || Products.IsMatch(text));

    [Fact]
    public void No_file_names_these_companies_or_their_products()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "UILibrary.slnx"))) root = root.Parent!;
        var (files, found) = (0, new List<string>());
        foreach (var file in Files(root))
        {
            var name = Path.GetRelativePath(root.FullName, file.FullName);
            if (Names.IsMatch(name)) found.Add(name);
            if (!Text.Contains(file.Extension.ToLowerInvariant())) continue;
            files++;
            var number = 0;
            foreach (var line in File.ReadLines(file.FullName))
            {
                number++;
                if (Names.IsMatch(line) || Products.IsMatch(line)) found.Add($"{name}:{number}");
            }
        }
        Assert.True(files > 300, $"only {files} files were read");
        Assert.Empty(found);
    }

    private static IEnumerable<FileInfo> Files(DirectoryInfo folder) =>
        folder.EnumerateFiles().Concat(folder.EnumerateDirectories().Where(d => !Skipped.Contains(d.Name)).SelectMany(Files));
}
