namespace UILibrary.Wpf.CodeEditing;

/// <summary>The languages that come with the editor.</summary>
internal static class CodeLanguages
{
    private static CodeSpan Line(string start) => new(start, null, CodeKind.Comment);
    private static CodeSpan Block(string start, string end) => new(start, end, CodeKind.Comment) { IsMultiline = true };
    private static CodeSpan Text(string sign, char? escape = '\\') => new(sign, sign, CodeKind.String) { Escape = escape };
    private static CodeSpan Long(string start, string end, char? escape = null) => new(start, end, CodeKind.String) { IsMultiline = true, Escape = escape };

    private const string CTypes = "bool char double float int long short void unsigned signed";
    private const string CWords = "break case continue default do else enum for goto if return sizeof static struct switch while const";

    public static IEnumerable<CodeLanguage> All() =>
    [
        new("Structured Text", ".st", ".iecst", ".scl")
        {
            IgnoreCase = true, LineComment = "//", Folding = CodeFolding.Words,
            Keywords = "ABSTRACT ACTION AND AND_THEN AT BY CASE CONFIGURATION CONSTANT CONTINUE DO ELSE ELSIF END_ACTION END_CASE END_CONFIGURATION END_FOR END_FUNCTION END_FUNCTION_BLOCK END_IF END_INTERFACE END_METHOD " +
                "END_NAMESPACE END_PROGRAM END_PROPERTY END_REPEAT END_RESOURCE END_STEP END_STRUCT END_TRANSITION END_TYPE END_UNION END_VAR END_WHILE EXIT EXTENDS FALSE FINAL FOR FUNCTION FUNCTION_BLOCK GOTO IF IMPLEMENTS " +
                "INITIAL_STEP INTERFACE INTERNAL METHOD MOD NAMESPACE NON_RETAIN NOT NULL OF ON OR OR_ELSE OVERRIDE PERSISTENT PRIORITY PRIVATE PROGRAM PROPERTY PROTECTED PUBLIC READ_ONLY READ_WRITE REPEAT RESOURCE RETAIN RETURN " +
                "STEP STRUCT SUPER TASK THEN THIS TO TRANSITION TRUE TYPE UNION UNTIL USING VAR VAR_ACCESS VAR_CONFIG VAR_EXTERNAL VAR_GLOBAL VAR_INPUT VAR_IN_OUT VAR_OUTPUT VAR_TEMP WHILE WITH XOR",
            Types = "BOOL BYTE WORD DWORD LWORD SINT INT DINT LINT USINT UINT UDINT ULINT REAL LREAL TIME LTIME DATE LDATE TIME_OF_DAY TOD LTOD DATE_AND_TIME DT LDT STRING WSTRING CHAR WCHAR ARRAY POINTER REFERENCE ANY",
            Spans = [Block("(*", "*)") with { IsNested = true }, Block("/*", "*/"), Line("//"), new("{", "}", CodeKind.Address) { IsMultiline = true }, Text("'", '$'), Text("\"", '$')],
            Patterns =
            [
                new(@"%[IQM][XBWDL]?(\*|[0-9]+(\.[0-9]+)*)", CodeKind.Address, "%"),
                new(@"(T|TIME|LT|LTIME|D|DATE|LD|LDATE|TOD|LTOD|TIME_OF_DAY|DT|LDT|DATE_AND_TIME)\#[-\w.:]+", CodeKind.Number, "TLD"),
                new(@"(2|8|16)\#[0-9A-F_]+", CodeKind.Number, "128"),
                new(@"[0-9][0-9_]*(?=\.\.)", CodeKind.Number, "0123456789"),
            ],
            MiddleWords = "ELSE ELSIF UNTIL", FlatBlocks = "PROGRAM FUNCTION FUNCTION_BLOCK METHOD PROPERTY ACTION TRANSITION",
            Blocks =
            [
                .. "PROGRAM FUNCTION FUNCTION_BLOCK METHOD PROPERTY ACTION INTERFACE TYPE STRUCT UNION IF CASE FOR WHILE REPEAT NAMESPACE CONFIGURATION RESOURCE STEP TRANSITION".Split(' ').Select(w => (w, "END_" + w)),
                ("INITIAL_STEP", "END_STEP"),
                .. "VAR VAR_ACCESS VAR_CONFIG VAR_EXTERNAL VAR_GLOBAL VAR_INPUT VAR_IN_OUT VAR_OUTPUT VAR_TEMP".Split(' ').Select(w => (w, "END_VAR")),
            ],
        },
        new("C#", ".cs", ".csx")
        {
            LineComment = "//", Folding = CodeFolding.Brackets,
            Keywords = "abstract as async await base break case catch checked class const continue default delegate do else enum event explicit extern false finally fixed for foreach get global goto if implicit in init interface internal is lock " +
                "namespace new null operator or and not out override params partial private protected public readonly record ref required return sealed set sizeof stackalloc static struct switch this throw true try typeof unchecked unsafe using " +
                "var virtual volatile when where while with yield",
            Types = "bool byte char decimal double dynamic float int long nint nuint object sbyte short string uint ulong ushort void",
            Spans =
            [
                Line("//"), Block("/*", "*/"), Text("\""), Text("'"), Text("$\"", '\\') with { End = "\"" }, Long("\"\"\"", "\"\"\""), Long("$\"\"\"", "\"\"\""), Long("$$\"\"\"", "\"\"\""),
                Long("@\"", "\"") with { DoublesEnd = true }, Long("$@\"", "\"") with { DoublesEnd = true }, Long("@$\"", "\"") with { DoublesEnd = true },
            ],
            Patterns =
            [
                new(@"(?<=^\s*)\#\s*\w+", CodeKind.Address, "#"),
                // The values in a text can have texts of their own.
                new("""\$"(?!"")(?>[^"{\\]|\\.|\{\{|\{(?>[^{}"]|"(?>[^"\\]|\\.)*"|\{[^{}]*\})*\})*["]""", CodeKind.String, "$"),
            ],
        },
        new("C++", ".cpp", ".cc", ".cxx", ".c", ".h", ".hpp", ".ino")
        {
            LineComment = "//", Folding = CodeFolding.Brackets,
            Keywords = CWords + " alignas alignof and asm auto catch class concept consteval constexpr constinit const_cast co_await co_return co_yield decltype delete dynamic_cast explicit export extern false friend inline mutable namespace new " +
                "noexcept not nullptr operator or override final private protected public register reinterpret_cast requires static_cast template this throw true try typedef typeid typename union using virtual volatile",
            Types = CTypes + " wchar_t char8_t char16_t char32_t size_t int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t",
            Spans = [Line("//"), Block("/*", "*/"), Text("\""), Text("'")],
            Patterns = [new(@"(?<=^\s*)\#\s*\w+", CodeKind.Address, "#")],
        },
        new("Java", ".java")
        {
            LineComment = "//", Folding = CodeFolding.Brackets,
            Keywords = "abstract assert break case catch class const continue default do else enum extends false final finally for goto if implements import instanceof interface native new null package permits private protected public record return " +
                "sealed static strictfp super switch synchronized this throw throws transient true try var volatile while yield",
            Types = "boolean byte char double float int long short void String Object",
            Spans = [Line("//"), Block("/*", "*/"), Long("\"\"\"", "\"\"\"", '\\'), Text("\""), Text("'")],
            Patterns = [new(@"@\w+", CodeKind.Address, "@")],
        },
        new("JavaScript", ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx")
        {
            LineComment = "//", Folding = CodeFolding.Brackets, WordSigns = "$",
            Keywords = "abstract as async await break case catch class const continue debugger declare default delete do else enum export extends false finally for from function get if implements import in instanceof interface keyof let namespace new " +
                "null of private protected public readonly return set static super switch this throw true try type typeof undefined var void while with yield",
            Types = "any bigint boolean never number object string symbol unknown",
            Spans = [Line("//"), Block("/*", "*/"), Text("\""), Text("'"), Long("`", "`", '\\')],
            // A slash where a value can stand starts a pattern.
            Patterns = [new(@"(?<=(^|[=(,:;!&|?{}\[]|\breturn)\s*)/(?![*/])(\\.|\[(\\.|[^\]\\])*\]|[^/\\\[])+/[a-z]*", CodeKind.String, "/")],
        },
        new("Json", ".json", ".jsonc")
        {
            LineComment = "//", Folding = CodeFolding.Brackets, Keywords = "true false null",
            Spans = [Line("//"), Block("/*", "*/"), Text("\"")],
            Patterns = [new(@"""(\\.|[^""\\])*""(?=\s*:)", CodeKind.Address, "\"")],
        },
        new("CSS", ".css", ".scss", ".less")
        {
            Folding = CodeFolding.Brackets, WordSigns = "-",
            Spans = [Block("/*", "*/"), Text("\""), Text("'")],
            Patterns =
            [
                new(@"[a-z-]+(?=\s*:\s)", CodeKind.Type), new(@"\#[0-9a-f]{3,8}\b", CodeKind.Number, "#"), new(@"[@!][a-z-]+", CodeKind.Address, "@!"), new(@"[.\#]?-?[a-z_][\w-]*(?=[^;:{}]*\{)", CodeKind.Keyword),
                new(@"-?[0-9]*\.?[0-9]+(%|[a-z]+)?", CodeKind.Number, "-.0123456789"),
            ],
        },
        new("PowerShell", ".ps1", ".psm1", ".psd1")
        {
            IgnoreCase = true, LineComment = "#", Folding = CodeFolding.Brackets, WordSigns = "-",
            Keywords = "begin break catch class continue data do dynamicparam else elseif end enum exit filter finally for foreach from function hidden if in param process return static switch throw trap try until using while " +
                "-and -or -not -xor -eq -ne -gt -ge -lt -le -like -notlike -match -notmatch -contains -notcontains -in -notin -replace -split -join -is -isnot -as -f",
            Spans = [Line("#"), Block("<#", "#>"), Long("@\"", "\"@"), Long("@'", "'@"), Long("\"", "\"", '`'), Long("'", "'")],
            Patterns = [new(@"\$(\{[^}]*\}|[\w:?]+)", CodeKind.Address, "$"), new(@"\[[\w.]+(\[\])?\]", CodeKind.Type, "[")],
        },
        new("Python", ".py", ".pyw")
        {
            LineComment = "#", Folding = CodeFolding.Indents,
            Keywords = "False None True and as assert async await break class continue def del elif else except finally for from global if import in is lambda match case nonlocal not or pass raise return try while with yield",
            Types = "bool bytes complex dict float frozenset int list object set str tuple",
            Spans = [Line("#"), Long("\"\"\"", "\"\"\"", '\\'), Long("\'\'\'", "\'\'\'", '\\'), Text("\""), Text("'")],
            Patterns = [new(@"(?<=^\s*)@[\w.]+", CodeKind.Address, "@")],
        },
        new("SQL", ".sql")
        {
            IgnoreCase = true, LineComment = "--",
            Keywords = "ADD ALL ALTER AND ANY AS ASC BEGIN BETWEEN BY CASCADE CASE CHECK COLUMN COMMIT CONSTRAINT CREATE CROSS CURSOR DATABASE DECLARE DEFAULT DELETE DESC DISTINCT DROP ELSE END EXCEPT EXEC EXECUTE EXISTS FETCH FOR FOREIGN FROM FULL " +
                "FUNCTION GO GRANT GROUP HAVING IDENTITY IF IN INDEX INNER INSERT INTERSECT INTO IS JOIN KEY LEFT LIKE LIMIT MERGE NOT NULL OFFSET ON OR ORDER OUTER OVER PARTITION PRIMARY PROCEDURE REFERENCES RETURN RETURNS REVOKE RIGHT ROLLBACK " +
                "SELECT SET TABLE THEN TOP TRANSACTION TRIGGER TRUNCATE UNION UNIQUE UPDATE USE USING VALUES VIEW WHEN WHERE WHILE WITH",
            Types = "BIGINT BINARY BIT BLOB BOOLEAN CHAR DATE DATETIME DATETIME2 DECIMAL FLOAT INT INTEGER MONEY NCHAR NUMERIC NVARCHAR REAL SMALLINT TEXT TIME TIMESTAMP TINYINT UNIQUEIDENTIFIER VARBINARY VARCHAR XML",
            Spans = [Line("--"), Block("/*", "*/"), Long("'", "'")],
            Patterns = [new(@"@@?\w+", CodeKind.Address, "@")],
        },
        new("Visual Basic", ".vb", ".vbs", ".bas")
        {
            IgnoreCase = true, LineComment = "'",
            Keywords = "AddHandler AddressOf And AndAlso As ByRef ByVal Call Case Catch Class Const Continue Declare Default Delegate Dim DirectCast Do Each Else ElseIf End Enum Event Exit False Finally For Friend Function Get GoTo Handles If " +
                "Implements Imports In Inherits Interface Is IsNot Let Like Loop Me Mod Module MustInherit MustOverride MyBase Namespace New Next Not Nothing Of On Option Optional Or OrElse Overloads Overridable Overrides ParamArray Partial Private " +
                "Property Protected Public RaiseEvent ReadOnly ReDim Rem RemoveHandler Resume Return Select Set Shadows Shared Static Step Stop Structure Sub SyncLock Then Throw To True Try TryCast TypeOf Until Using When While With WithEvents WriteOnly Xor",
            Types = "Boolean Byte Char Date Decimal Double Integer Long Object SByte Short Single String UInteger ULong UShort Variant",
            Spans = [Line("'"), new("\"", "\"", CodeKind.String)],
            Patterns = [new(@"\#(If|ElseIf|Else|End|Region|Const)\b", CodeKind.Address, "#")],
        },
        new("INI", ".ini", ".cfg", ".conf", ".toml", ".properties")
        {
            LineComment = ";",
            Spans = [Line(";"), Line("#"), new("\"", "\"", CodeKind.String)],
            Patterns = [new(@"(?<=^\s*)\[[^\]]*\]", CodeKind.Keyword, "["), new(@"(?<=^\s*)[^=;#\[]+?(?=\s*=)", CodeKind.Type)],
        },
        new("Markdown", ".md", ".markdown")
        {
            Spans = [new("```", "```", CodeKind.String) { IsMultiline = true }, new("`", "`", CodeKind.String), Block("<!--", "-->")],
            Patterns =
            [
                new(@"(?<=^\s{0,3})\#{1,6}\s.*", CodeKind.Keyword, "#"), new(@"(?<=^\s{0,3})>.*", CodeKind.Comment, ">"), new(@"!?\[[^\]]*\]\([^)]*\)", CodeKind.Address, "![") , new(@"\*\*[^*]+\*\*|\*[^*\s][^*]*\*", CodeKind.Type, "*"),
                new(@"(?<=^\s*)([-*+]|[0-9]+\.)(?=\s)", CodeKind.Number, "-*+0123456789"),
            ],
        },
        new MarkupLanguage("XML", ".xml", ".xaml", ".csproj", ".props", ".targets", ".slnx", ".config", ".svg", ".xsd", ".xslt", ".resx", ".plist"),
        new MarkupLanguage("HTML", ".html", ".htm", ".xhtml"),
    ];

    /// <summary>XML and HTML, where a word means something else within a tag than outside.</summary>
    private sealed class MarkupLanguage(string name, params string[] extensions) : CodeLanguage(name, extensions)
    {
        private const int Comment = 1, Data = 2, Declaration = 3, Tag = 4, Double = 5, Single = 6;

        internal override bool HasOwnFolds => true;
        internal override bool HasLooseText => Name == "HTML";
        internal override bool IsInText(CodeState state) => state.Span is Data or Double or Single;

        internal override CodeState Read(string text, CodeState state, List<CodeToken> tokens, List<FoldSign> signs)
        {
            var (now, i) = (state.Span, 0);
            while (i < text.Length)
            {
                var start = i;
                switch (now)
                {
                    case Comment: To("-->", CodeKind.Comment, 0); break;
                    case Data: To("]]>", CodeKind.String, 0); break;
                    case Declaration: To(">", CodeKind.Address, 0); break;
                    case Double: To("\"", CodeKind.String, Tag); break;
                    case Single: To("'", CodeKind.String, Tag); break;
                    case Tag:
                        if (text[i] == '>' || text[i] == '/' && i + 1 < text.Length && text[i + 1] == '>')
                        {
                            i += text[i] == '>' ? 1 : 2;
                            Add(tokens, start, i - start, CodeKind.Keyword);
                            if (i - start == 2) signs.Add(new FoldSign(i, -1, ""));
                            now = 0;
                        }
                        else if (text[i] == '<') now = 0; // the tag was never closed
                        else if (text[i] is '"' or '\'')
                        {
                            now = text[i] == '"' ? Double : Single;
                            i++;
                            To(now == Double ? "\"" : "'", CodeKind.String, Tag, start);
                        }
                        else if (IsName(text[i]))
                        {
                            while (i < text.Length && IsName(text[i])) i++;
                            Add(tokens, start, i - start, CodeKind.Type);
                        }
                        else i++;
                        break;
                    default:
                        i = text.AsSpan(i).IndexOfAny('<', '&') is >= 0 and var next ? i + next : text.Length;
                        start = i;
                        if (i == text.Length) break;
                        if (Starts("<!--")) (now, i) = (Comment, i + 4);
                        else if (Starts("<![CDATA[")) (now, i) = (Data, i + 9);
                        else if (Starts("<!") || Starts("<?")) (now, i) = (Declaration, i + 2);
                        else if (text[i] == '&')
                        {
                            i++;
                            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '#')) i++;
                            if (i < text.Length && text[i] == ';') i++;
                            Add(tokens, start, i - start, CodeKind.Address);
                            break;
                        }
                        else
                        {
                            var isEnd = Starts("</");
                            i += isEnd ? 2 : 1;
                            var word = i;
                            while (i < text.Length && IsName(text[i])) i++;
                            if (i == word) break; // a sign on its own
                            Add(tokens, start, i - start, CodeKind.Keyword);
                            signs.Add(new FoldSign(isEnd ? i : start, isEnd ? -1 : 1, text[word..i]));
                            now = Tag;
                            break;
                        }
                        Add(tokens, start, i - start, now switch { Comment => CodeKind.Comment, Data => CodeKind.String, _ => CodeKind.Address });
                        break;
                }

                void To(string end, CodeKind kind, int then, int from = -1)
                {
                    if (from < 0) from = i;
                    var at = text.IndexOf(end, i, StringComparison.Ordinal);
                    i = at < 0 ? text.Length : at + end.Length;
                    if (at >= 0) now = then;
                    Add(tokens, from, i - from, kind);
                }
                bool Starts(string sign) => string.CompareOrdinal(text, i, sign, 0, sign.Length) == 0;
            }
            return new CodeState(now);
        }

        private static bool IsName(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or ':' or '.';
    }
}
