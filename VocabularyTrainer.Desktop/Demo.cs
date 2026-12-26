using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Desktop.Presentation;
using VocabularyTrainer.Desktop.Views;

namespace VocabularyTrainer.Desktop;

/// <summary>The measuring run: deal, flip, answers, Back and a restart of the deck.</summary>
internal static class Demo
{
	public static async Task PlayAsync(AppRoot root)
	{
		await Task.Delay(1200);
		var model = root.Session.GetRequiredService<TrainingViewModel>();
		await model.FlipAsync();
		await model.FlipAsync();
		for (var i = 0; i < 5; i++)
			await model.RememberAsync();
		await model.UndoAsync();
		for (var i = 0; i < 6; i++)
			await model.RememberAsync();
		await model.RefreshAsync();
		await Task.Delay(400);
	}
}
