using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VocabularyTrainer.UnitTests.Architecture;

// The rules of docs/assistant/architecture.md that a build alone would let slip.
public partial class ArchitectureTests
{
	private const string Exceptions = "docs/assistant/architecture-exceptions.md";

	// A file longer than this usually does more than one thing.
	private const int LongFile = 400;

	private static readonly string Root = FindRoot();

	/// <summary>Every project under src and the only projects it may reference.</summary>
	private static readonly Dictionary<string, string[]> References = new()
	{
		["Common"] = [],
		["VocabularyTrainer.Api.Contract"] = [],

		["VocabularyTrainer.Domain"] = ["Common"],
		["VocabularyTrainer.Application"] = ["Common", "VocabularyTrainer.Domain"],
		["VocabularyTrainer.DataAccess"] = ["Common", "VocabularyTrainer.Domain"],
		["VocabularyTrainer.DataAccess.SqlServer"] = ["Common", "VocabularyTrainer.Domain", "VocabularyTrainer.DataAccess"],
		["VocabularyTrainer.DataAccess.Sqlite"] = ["Common", "VocabularyTrainer.Domain", "VocabularyTrainer.DataAccess"],
		["VocabularyTrainer.Infrastructure"] = ["VocabularyTrainer.Domain"],
		["VocabularyTrainer.Api"] = ["Common", "VocabularyTrainer.Api.Contract", "VocabularyTrainer.Domain", "VocabularyTrainer.Application",
			"VocabularyTrainer.DataAccess", "VocabularyTrainer.DataAccess.SqlServer", "VocabularyTrainer.Infrastructure"],

		["VocabularyTrainer.Client.Core"] = ["Common"],
		["VocabularyTrainer.ApiClient"] = ["Common", "VocabularyTrainer.Api.Contract", "VocabularyTrainer.Client.Core"],
		// The one client project that may reach the server assemblies: the local mode runs their services.
		["VocabularyTrainer.Client.Local"] = ["Common", "VocabularyTrainer.Client.Core", "VocabularyTrainer.Domain", "VocabularyTrainer.Application",
			"VocabularyTrainer.DataAccess.Sqlite"],

		["VocabularyTrainer.Presentation"] = ["Common", "VocabularyTrainer.Client.Core"],
		["VocabularyTrainer.Ui"] = ["VocabularyTrainer.Presentation"],
		["VocabularyTrainer.SampleData"] = ["Common", "VocabularyTrainer.Client.Core", "VocabularyTrainer.ApiClient", "VocabularyTrainer.Presentation"],

		["VocabularyTrainer.Desktop"] = ["Common", "VocabularyTrainer.Client.Core", "VocabularyTrainer.ApiClient", "VocabularyTrainer.Presentation",
			"VocabularyTrainer.Ui", "VocabularyTrainer.SampleData", "VocabularyTrainer.Client.Local"],
		["VocabularyTrainer.WinForms"] = ["Common", "VocabularyTrainer.Client.Core", "VocabularyTrainer.Client.Local"],
	};

	[Fact]
	public void Projects_ReferenceOnlyWhatTheirLayerAllows()
	{
		var projects = Directory.GetFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories);

		Assert.Equal(References.Keys.Order(), projects.Select(project => Path.GetFileNameWithoutExtension(project)).Order());
		Assert.All(projects, project =>
		{
			var name = Path.GetFileNameWithoutExtension(project);
			var referenced = XDocument.Load(project).Descendants("ProjectReference")
				.Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')));
			var forbidden = referenced.Except(References[name]).ToList();

			Assert.True(forbidden.Count == 0, $"{name} must not reference {string.Join(", ", forbidden)}");
		});
	}

	// The solution shows the layers only while its folders are those of the disk.
	[Fact]
	public void SolutionFolders_MirrorTheDisk()
	{
		var solution = File.ReadAllText(Path.Combine(Root, "VocabularyTrainer.sln"));
		var entries = SolutionEntryPattern().Matches(solution)
			.ToDictionary(entry => entry.Groups["id"].Value, entry => (Name: entry.Groups["name"].Value, Path: entry.Groups["path"].Value.Replace('\\', '/')));
		var parents = NestingPattern().Matches(solution).ToDictionary(line => line.Groups["child"].Value, line => line.Groups["parent"].Value);

		string FolderOf(string id) =>
			parents.TryGetValue(id, out var parent) ? $"{FolderOf(parent)}/{entries[parent].Name}".TrimStart('/') : "";

		var projects = entries.Where(entry => entry.Value.Path.EndsWith("proj", StringComparison.Ordinal)).ToList();

		Assert.NotEmpty(projects);
		Assert.All(projects, project =>
		{
			var onDisk = project.Value.Path.Split('/')[..^2];
			Assert.Equal(string.Join('/', onDisk[0] == "src" ? onDisk[1..] : onDisk), FolderOf(project.Key));
		});
	}

	// What is shared by platforms must not know one of them.
	[Theory]
	[InlineData("src/shared")]
	[InlineData("src/server")]
	[InlineData("src/clients/shared")]
	[InlineData("src/clients/app/VocabularyTrainer.Presentation")]
	[InlineData("src/clients/app/VocabularyTrainer.SampleData")]
	public void CodeBelowTheInterface_DoesNotKnowTheUiToolkit(string folder) =>
		AssertNowhere(folder, ToolkitPattern());

	[Theory]
	[InlineData("src/clients/shared")]
	[InlineData("src/clients/app")]
	public void SharedClientCode_UsesNothingOfOnePlatform(string folder) =>
		AssertNowhere(folder, PlatformPattern());

	[Fact]
	public void Presentation_DoesNotKnowHttpOrApiClient() =>
		AssertNowhere("src/clients/app/VocabularyTrainer.Presentation", HttpPattern());

	[Fact]
	public void Presentation_DoesNotWriteLogFilesDirectly() =>
		AssertNowhere("src/clients/app/VocabularyTrainer.Presentation", LogFilePattern());

	// A theme is a descriptor; code that asks which one it is would have to be edited for every new theme.
	[Fact]
	public void OnlyTheThemeDescriptors_NameAThemeInCode() =>
		AssertNowhere("src/clients/app", ThemePattern(), "Styling/Look.cs");

	// The server declares how an algorithm behaves; a client only words it.
	[Fact]
	public void Clients_DoNotBranchOnAnAlgorithm() =>
		Assert.All(new[] { "src/clients/shared", "src/clients/app/VocabularyTrainer.Ui", "src/clients/app/VocabularyTrainer.Presentation", "src/clients/windows/VocabularyTrainer.Desktop" },
			folder => AssertNowhere(folder, AlgorithmPattern(), "AlgorithmPresentation.cs", "AlgorithmCodes.cs"));

	[Fact]
	public void LongFiles_HaveTheirReasonWrittenDown()
	{
		var register = File.ReadAllText(Path.Combine(Root, Exceptions));

		// Migrations of EF Core are generated; their length says nothing about a design.
		var unexplained = Sources("src")
			.Where(source => !source.Replace('\\', '/').Contains("/Migrations/"))
			.Where(source => File.ReadLines(source).Count() > LongFile)
			.Select(source => Path.GetRelativePath(Root, source).Replace('\\', '/'))
			.Where(path => !HasLongFileException(register, path))
			.ToList();

		Assert.True(unexplained.Count == 0, $"Split these or give the reason in {Exceptions}: {string.Join(", ", unexplained)}");
	}

	[Fact]
	public void LongFileException_DoesNotApplyToAnotherPathWithTheSameName()
	{
		const string register = "| `src/a/Example.cs` | reason | revisit |";

		Assert.True(HasLongFileException(register, "src/a/Example.cs"));
		Assert.False(HasLongFileException(register, "src/b/Example.cs"));
	}

	private static bool HasLongFileException(string register, string path) =>
		register.Contains($"`{path}`", StringComparison.Ordinal);

	private static void AssertNowhere(string folder, Regex pattern, params string[] allowed)
	{
		var sources = Sources(folder).ToList();
		var found = sources
			.Where(source => !allowed.Any(end => source.Replace('\\', '/').EndsWith(end, StringComparison.Ordinal)))
			.Where(source => pattern.IsMatch(File.ReadAllText(source)))
			.Select(source => Path.GetRelativePath(Root, source))
			.ToList();

		Assert.NotEmpty(sources);
		Assert.True(found.Count == 0, $"'{pattern}' found in {string.Join(", ", found)}");
	}

	private static IEnumerable<string> Sources(string folder) =>
		Directory.EnumerateFiles(Path.Combine(Root, folder), "*.cs", SearchOption.AllDirectories)
			.Where(path => !Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

	private static string FindRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
			directory = directory.Parent;

		return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
	}

	[GeneratedRegex("""^Project\("[^"]+"\) = "(?<name>[^"]+)", "(?<path>[^"]+)", "(?<id>[^"]+)"\r?$""", RegexOptions.Multiline)]
	private static partial Regex SolutionEntryPattern();

	[GeneratedRegex(@"^\s*(?<child>\{[^}]+\}) = (?<parent>\{[^}]+\})\r?$", RegexOptions.Multiline)]
	private static partial Regex NestingPattern();

	[GeneratedRegex(@"\busing Avalonia\b|\bAvalonia\.\w|\bSystem\.Windows\.Forms\b")]
	private static partial Regex ToolkitPattern();

	[GeneratedRegex(@"\[DllImport|\[LibraryImport|\bProtectedData\b|\bMicrosoft\.Win32\b|\bSystem\.Windows\b")]
	private static partial Regex PlatformPattern();

	[GeneratedRegex(@"\bVocabularyTrainer\.ApiClient\b|\bSystem\.Net\b|\bHttpClient\b|\bHttpRequestException\b|\bHttpStatusCode\b")]
	private static partial Regex HttpPattern();

	[GeneratedRegex(@"\bFile\.AppendAllText(?:Async)?\s*\(")]
	private static partial Regex LogFilePattern();

	[GeneratedRegex(@"\bTableTheme\.\w")]
	private static partial Regex ThemePattern();

	[GeneratedRegex(@"==\s*AlgorithmCodes\.(Fsrs|Leitner|WeightBased)\b|!=\s*AlgorithmCodes\.(Fsrs|Leitner|WeightBased)\b|""(Fsrs|Leitner)""")]
	private static partial Regex AlgorithmPattern();
}
