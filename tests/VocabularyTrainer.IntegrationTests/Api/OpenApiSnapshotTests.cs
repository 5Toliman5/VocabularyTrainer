using System.Diagnostics;
using System.Text.Json.Nodes;

namespace VocabularyTrainer.IntegrationTests.ApiTests
{
	// Needs no database: the export mode builds the document without touching any service.
	public class OpenApiSnapshotTests
	{
		[Fact]
		public async Task ExportedContract_MatchesTheCommittedSnapshot()
		{
			var exported = Path.Combine(Path.GetTempPath(), $"openapi-{Guid.NewGuid():N}.json");

			try
			{
				var start = new ProcessStartInfo("dotnet") { RedirectStandardError = true };
				start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "VocabularyTrainer.Api.dll"));
				start.ArgumentList.Add("--export-openapi");
				start.ArgumentList.Add(exported);

				using var process = Process.Start(start);
				var errors = await process.StandardError.ReadToEndAsync();
				await process.WaitForExitAsync();

				Assert.True(process.ExitCode == 0, errors);
				var expected = await ReadAsync(Path.Combine(RepositoryRoot(), "openapi-v1.json"));
				Assert.True(JsonNode.DeepEquals(expected, await ReadAsync(exported)),
					"The API contract changed. Run tools/generate-sdk.ps1 and review openapi-v1.json.");
			}
			finally
			{
				File.Delete(exported);
			}
		}

		// Line endings inside descriptions depend on the checkout, not on the contract.
		private static async Task<JsonNode> ReadAsync(string path) =>
			JsonNode.Parse((await File.ReadAllTextAsync(path)).Replace("\\r\\n", "\\n"));

		private static string RepositoryRoot()
		{
			var directory = new DirectoryInfo(AppContext.BaseDirectory);

			while (!File.Exists(Path.Combine(directory.FullName, "VocabularyTrainer.sln")))
			{
				directory = directory.Parent;
			}

			return directory.FullName;
		}
	}
}
