using System.Text.RegularExpressions;

namespace VocabularyTrainer.UnitTests.Documentation
{
	public partial class DocumentationTests
	{
		private static readonly string Root = FindRoot();

		[Fact]
		public void RelativeLinks_PointToExistingFiles()
		{
			var broken = new List<string>();

			foreach (var file in Documents())
			{
				foreach (Match link in LinkPattern().Matches(File.ReadAllText(file)))
				{
					var target = link.Groups[1].Value;
					if (target.Contains("://") || target.StartsWith('#')) continue;

					var path = Path.Combine(Path.GetDirectoryName(file)!, target.Split('#')[0]);
					if (!File.Exists(path) && !Directory.Exists(path))
					{
						broken.Add($"{Path.GetRelativePath(Root, file)} -> {target}");
					}
				}
			}

			Assert.Empty(broken);
		}

		[Fact]
		public void EverySpecification_IsListedInTheIndex()
		{
			var specs = Path.Combine(Root, "specs");
			var index = File.ReadAllText(Path.Combine(specs, "README.md"));

			var missing = Directory.GetFiles(specs, "*.md")
				.Select(file => Path.GetFileName(file))
				.Where(name => name is not ("README.md" or "template.md") && !index.Contains($"({name})"));

			Assert.Empty(missing);
		}

		// Both are read in most agent sessions, so their size is paid every time.
		[Theory]
		[InlineData("AGENTS.md", 8000)]
		[InlineData("docs/status.md", 3000)]
		public void FrequentlyReadDocuments_StayShort(string name, int limit)
		{
			var length = File.ReadAllText(Path.Combine(Root, name)).ReplaceLineEndings("\n").Length;

			Assert.True(length <= limit, $"{name} has {length} characters, the limit is {limit}. Move details to a reference document.");
		}

		private static IEnumerable<string> Documents()
		{
			return new[] { "docs", "specs", "tools" }
				.SelectMany(folder => Directory.GetFiles(Path.Combine(Root, folder), "*.md", SearchOption.AllDirectories))
				.Append(Path.Combine(Root, "AGENTS.md"))
				.Append(Path.Combine(Root, "CLAUDE.md"));
		}

		private static string FindRoot()
		{
			var directory = new DirectoryInfo(AppContext.BaseDirectory);
			while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
			{
				directory = directory.Parent;
			}

			return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
		}

		[GeneratedRegex(@"\]\(([^)\s]+)\)")]
		private static partial Regex LinkPattern();
	}
}
