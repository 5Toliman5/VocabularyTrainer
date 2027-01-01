using VocabularyTrainer.Presentation;
using System.Runtime.Versioning;
using System.Text;
using VocabularyTrainer.Desktop.Session;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class SessionStorageTests
{
	[Fact]
	[SupportedOSPlatform("windows")]
	public async Task Token_IsStoredEncrypted_AndSurvivesANewStore()
	{
		Assert.SkipUnless(OperatingSystem.IsWindows(), "DPAPI exists only on Windows.");
		var folder = Directory.CreateTempSubdirectory("vt-session-").FullName;
		try
		{
			var path = Path.Combine(folder, "session.dat");
			var store = new DpapiTokenStore(path, new NullErrorLog());
			using (await store.AcquireAsync(TestContext.Current.CancellationToken))
				store.Save("a-refresh-token");

			Assert.DoesNotContain("a-refresh-token", Encoding.UTF8.GetString(File.ReadAllBytes(path)));
			Assert.Equal("a-refresh-token", new DpapiTokenStore(path, new NullErrorLog()).Load());

			File.WriteAllText(path, "damaged");
			Assert.Null(store.Load());

			store.Clear();
			Assert.False(File.Exists(path));
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[Fact]
	[SupportedOSPlatform("windows")]
	public void EveryServer_HasItsOwnFile()
	{
		Assert.SkipUnless(OperatingSystem.IsWindows(), "DPAPI exists only on Windows.");
		var local = DpapiTokenStore.PathFor(new Uri("http://localhost:8080/"));

		Assert.Equal(local, DpapiTokenStore.PathFor(new Uri("http://LOCALHOST:8080/")));
		Assert.NotEqual(local, DpapiTokenStore.PathFor(new Uri("https://example.test/")));
	}

	[Fact]
	public void Address_ComesFromTheOptionOrTheFile_AndHasNoDefault()
	{
		var folder = Directory.CreateTempSubdirectory("vt-config-").FullName;
		try
		{
			Assert.Null(ClientConfig.ApiAddress([], folder));

			File.WriteAllText(Path.Combine(folder, ClientConfig.FileName), """{ "ApiBaseUrl": "http://localhost:8080/words" }""");
			Assert.Equal("http://localhost:8080/words/", ClientConfig.ApiAddress([], folder)!.AbsoluteUri);
			Assert.Equal("https://example.test/", ClientConfig.ApiAddress(["--api", "https://example.test"], folder)!.AbsoluteUri);
			Assert.Null(ClientConfig.ApiAddress(["--api"], folder));
			Assert.Null(ClientConfig.ApiAddress(["--api", "ftp://example.test"], folder));

			File.WriteAllText(Path.Combine(folder, ClientConfig.FileName), "[]");
			Assert.Null(ClientConfig.ApiAddress([], folder));
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
