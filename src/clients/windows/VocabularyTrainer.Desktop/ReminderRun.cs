using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Presentation;
using VocabularyTrainer.Presentation.Settings;

namespace VocabularyTrainer.Desktop;

/// <summary>The wake-up: no window, one look at what is due, and the program ends.</summary>
internal static class ReminderRun
{
	public static async Task CheckAsync(ServiceProvider services, DateTime now)
	{
		using var scope = services.CreateScope();
		var provider = scope.ServiceProvider;
		var platform = provider.GetRequiredService<IReminderPlatform>();

		if (!await provider.GetRequiredService<IAccountClient>().TryRestoreSessionAsync())
		{
			// Signed out, unlike unreachable, leaves nothing to wake up for.
			if (!provider.GetRequiredService<IAccountClient>().RestoreUnavailable)
				platform.Cancel();
			else
				provider.GetRequiredService<IErrorLog>().Write(new HttpRequestException("The reminder could not reach the server."));
			return;
		}

		await provider.GetRequiredService<Reminders>().CheckAsync(now);
	}
}
