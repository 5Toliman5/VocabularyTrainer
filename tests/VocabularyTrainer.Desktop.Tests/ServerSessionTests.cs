using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.ApiClient.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Resources;
using VocabularyTrainer.Desktop.Session;
using VocabularyTrainer.Desktop.Settings;
using VocabularyTrainer.Desktop.Training;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop.Tests;

public sealed class ServerSessionTests
{
	[Fact]
	public Task SignIn_KeepsTheSessionForTheScreens_AndARestartRestoresIt() => Headless.Run(async () =>
	{
		using var api = Server();
		var saved = new MemoryTokenStore();
		var (root, window) = await StartAsync(api, saved);
		Assert.Null(root.SignIn!.DemoHint);

		await SignInAsync(root, 1);

		Assert.Equal("apple", Training(root).Current!.Value);
		var first = saved.Load();
		Assert.NotNull(first);
		window.Close();

		var (again, restarted) = await StartAsync(api, saved);

		Assert.Null(again.SignIn);
		Assert.Equal("apple", Training(again).Current!.Value);
		Assert.NotEqual(first, saved.Load());
		restarted.Close();
	});

	[Fact]
	public Task SigningOut_LeavesNothingOfTheAccountToTheNext() => Headless.Run(async () =>
	{
		using var api = Server();
		api.AddWord(2, "pear");
		var saved = new MemoryTokenStore();
		var (root, window) = await StartAsync(api, saved);
		await SignInAsync(root, 1);
		var former = saved.Load()!;

		await root.Session.GetRequiredService<AccountViewModel>().SignOutAsync();
		await Headless.SettleAsync();

		Assert.Null(saved.Load());
		Assert.DoesNotContain(former, api.RefreshTokens);
		Assert.Equal("", root.SignIn!.Error);

		await SignInAsync(root, 2);

		Assert.Equal("User 2", root.Session.GetRequiredService<ShellViewModel>().UserName);
		Assert.Equal("pear", Training(root).Current!.Value);
		window.Close();
	});

	[Fact]
	public Task ARejectedSavedSession_AsksToSignIn() => Headless.Run(async () =>
	{
		using var api = Server();
		var saved = new MemoryTokenStore();
		saved.Save("revoked");

		var (root, window) = await StartAsync(api, saved);

		Assert.False(root.SignIn!.CanRestore);
		Assert.Null(saved.Load());
		window.Close();
	});

	[Fact]
	public Task AnUnavailableServerAtStart_KeepsTheTokenAndOffersARetry() => Headless.Run(async () =>
	{
		using var api = Server();
		var saved = new MemoryTokenStore();
		var (root, window) = await StartAsync(api, saved);
		await SignInAsync(root, 1);
		window.Close();
		var token = saved.Load();
		api.Unavailable = true;

		var (again, restarted) = await StartAsync(api, saved);

		Assert.True(again.SignIn!.CanRestore);
		Assert.Equal(Strings.ServerUnavailable, again.SignIn.Error);
		Assert.Equal(token, saved.Load());
		await Headless.SnapshotAsync(restarted, "server-unavailable-sign-in");

		await again.SignIn.RestoreAsync();
		Assert.True(again.SignIn.CanRestore);

		api.Unavailable = false;
		await again.SignIn.RestoreAsync();
		await Headless.SettleAsync();

		Assert.Null(again.SignIn);
		Assert.Equal("apple", Training(again).Current!.Value);
		restarted.Close();
	});

	[Fact]
	public Task ASessionRevokedDuringWork_ReturnsToSignInAndSaysWhy() => Headless.Run(async () =>
	{
		using var api = Server();
		var saved = new MemoryTokenStore();
		var (root, window) = await StartAsync(api, saved);
		await SignInAsync(root, 1);
		api.RevokeSessions();

		await Training(root).RememberAsync();
		await Headless.SettleAsync();

		Assert.Equal(Strings.SessionExpired, root.SignIn!.Error);
		Assert.Null(saved.Load());
		window.Close();
	});

	[Fact]
	public Task AnAnswerCutOff_IsRepeatedUnderTheSameId_AndUndoneByIt() => Headless.Run(async () =>
	{
		using var api = Server();
		var (root, window) = await StartAsync(api, new MemoryTokenStore());
		await SignInAsync(root, 1);
		var training = Training(root);
		api.DropNextReview = true;

		await training.RememberAsync();

		Assert.Equal("apple", training.Current!.Value);
		Assert.Equal(0, training.PileCount);

		await training.RememberAsync();
		await training.UndoAsync();

		var sent = api.Requests.Where(request => request.Path == "/api/v1/training/review/100").ToList();
		Assert.Equal(2, sent.Count);
		Assert.Equal(sent[0].Body, sent[1].Body);
		var id = System.Text.Json.JsonDocument.Parse(sent[0].Body).RootElement.GetProperty("reviewId").GetString();
		Assert.Contains(api.Requests, request => request is { Method: "DELETE" } && request.Path == $"/api/v1/training/review/{id}");
		window.Close();
	});

	[Theory]
	[InlineData("WeightBased", false)]
	[InlineData("Sm2", true)]
	public Task Forgotten_ComesBackInTheBatchOnlyWithSm2(string algorithm, bool requeued) => Headless.Run(async () =>
	{
		using var api = Server();
		api.Algorithm = algorithm;
		var (root, window) = await StartAsync(api, new MemoryTokenStore());
		await SignInAsync(root, 1);
		var training = Training(root);
		var batches = Batches(api);

		await training.FlipAsync();
		await training.GradeAsync(ReviewGrade.Again);

		// WeightBased asks the server for the next batch; SM-2 still holds the card.
		Assert.Equal(requeued ? batches : batches + 1, Batches(api));
		window.Close();
	});

	[Fact]
	public Task AStaleEdit_DoesNotOverwrite() => Headless.Run(async () =>
	{
		using var api = Server();
		var (root, window) = await StartAsync(api, new MemoryTokenStore());
		await SignInAsync(root, 1);
		var words = root.Session.GetRequiredService<WordsViewModel>();
		await words.EnterAsync();
		await words.SelectAsync(words.Items[0]);
		await words.EditAsync();
		words.Editing!.Value = "mine";
		api.Words[1] = api.Words[1] with { Value = "theirs", DateModified = api.Words[1].DateModified.AddMinutes(1) };

		await words.SaveEditAsync();

		Assert.Equal("theirs", api.Words[1].Value);
		Assert.Null(words.Editing);
		Assert.Equal("theirs", words.Items[0].Value);
		window.Close();
	});

	[Fact]
	public Task WithoutAConnection_TheScreensSaySoAndCanRetry() => Headless.Run(async () =>
	{
		using var api = Server();
		var (root, window) = await StartAsync(api, new MemoryTokenStore());
		await SignInAsync(root, 1);
		var training = Training(root);
		var words = root.Session.GetRequiredService<WordsViewModel>();
		training.Invalidate();
		api.Unavailable = true;

		await training.EnterAsync();
		await words.EnterAsync();

		Assert.Equal(Strings.ServerUnavailableTitle, training.Empty!.Title);
		Assert.True(training.Empty.CanRefresh);
		Assert.Equal(WordsState.Failed, words.State);
		await Headless.SnapshotAsync(window, "server-unavailable-table");

		api.Unavailable = false;
		await training.RefreshAsync();
		await words.RetryAsync();

		Assert.Equal("apple", training.Current!.Value);
		Assert.Equal(WordsState.Ready, words.State);
		window.Close();
	});

	[Fact]
	public Task TheDateFilter_TakesTheWholeLastDay() => Headless.Run(async () =>
	{
		using var api = Server();
		var (root, window) = await StartAsync(api, new MemoryTokenStore());
		await SignInAsync(root, 1);
		var words = root.Session.GetRequiredService<WordsViewModel>();
		await words.EnterAsync();

		await words.QuickFilterAsync(QuickDates.Today);

		var query = api.Requests.Last(request => request.Path.Contains("dateTo=", StringComparison.Ordinal)).Path;
		var sent = Uri.UnescapeDataString(query.Split("dateTo=")[1].Split('&')[0]);
		Assert.Equal(DateTime.Today.AddDays(1).AddTicks(-1), DateTimeOffset.Parse(sent, System.Globalization.CultureInfo.InvariantCulture).LocalDateTime);
		Assert.Equal("", words.FilterHint.Replace(Strings.MyWordsSearchHint, ""));
		window.Close();
	});

	private static StubApi Server()
	{
		var api = new StubApi();
		api.AddWord(1, "apple");
		return api;
	}

	private static int Batches(StubApi api) => api.Requests.Count(request => request.Path.StartsWith("/api/v1/training/candidates", StringComparison.Ordinal));

	private static TrainingViewModel Training(AppRoot root) => root.Session.GetRequiredService<TrainingViewModel>();

	// A new provider over the same token store is what a restart of the program looks like.
	private static async Task<(AppRoot, Window)> StartAsync(StubApi api, ITokenStore saved)
	{
		var services = AppServices.BuildForServer(api.Address, new UiSettings(null) { Language = AppLanguage.English },
			registrations => registrations.AddScoped(_ => saved));
		var root = new AppRoot(services, new Animator { Instant = true });
		var window = Headless.Show(root);
		await root.StartAsync();
		await Headless.SettleAsync();
		return (root, window);
	}

	private static async Task SignInAsync(AppRoot root, int account)
	{
		var model = root.SignIn!;
		model.Email = $"{account}@example.test";
		model.Password = "stub";
		await model.SubmitAsync();
		await Headless.SettleAsync();
		Assert.Null(root.SignIn);
	}
}
