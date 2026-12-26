// Keeps the files with the translations of an app up to date.
//   dotnet run --project tools/Texts -- update <source of the app> <folder with the files> [languages] [--remove-unused]
//   dotnet run --project tools/Texts -- check  <source of the app> <folder with the files>
// "check" writes nothing. It ends with code 1 when a text is missing or has a mistake, for a build server.
using System.IO;
using UILibrary.Wpf;

var removeUnused = args.Contains("--remove-unused");
var given = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();
var others = args.Where(a => a.StartsWith("--", StringComparison.Ordinal) && a != "--remove-unused").ToArray();
if (others.Length > 0 || given is not (["update", _, _, ..] or ["check", _, _]) || removeUnused && given[0] == "check")
{
    if (others.Length > 0) Console.Error.WriteLine($"There is no option {others[0]}.");
    Console.Error.WriteLine("""
        Texts update <source of the app> <folder with the files> [languages] [--remove-unused]
        Texts check  <source of the app> <folder with the files>

        For example: Texts update src/MyApp src/MyApp/Texts de fr
        """);
    return 2;
}
try
{
    var found = TextScanner.Find(given[1]);
    Console.WriteLine($"{found.Texts.Count} texts in {given[1]}, and {UiTexts.BuiltIn.Count} of the library.");
    foreach (var unclear in found.Unclear) Console.WriteLine($"  {unclear.Path}({unclear.Line}): the text is only known while the app runs: {unclear.Code}");
    var isCheck = given[0] == "check";
    var files = isCheck ? TextTable.CheckFolder(given[2], found.Texts) : TextTable.UpdateFolder(given[2], found.Texts, given[3..], removeUnused);
    if (files.Count == 0)
    {
        Console.Error.WriteLine($"{given[2]} has no files. Name the languages, such as: de fr");
        return 2;
    }
    foreach (var file in files)
    {
        Console.WriteLine($"{file.Path}: {file.Added.Count} new, {file.Unused.Count} not used any more{(removeUnused && file.Unused.Count > 0 ? " and removed" : "")}, {file.Missing} without a translation, {file.Problems.Count} with a mistake");
        foreach (var problem in file.Problems) Console.WriteLine($"  \"{problem.Text}\" = \"{problem.Translation}\": {problem.Message}");
    }
    return isCheck && files.Any(f => f.Missing + f.Problems.Count > 0) ? 1 : 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
