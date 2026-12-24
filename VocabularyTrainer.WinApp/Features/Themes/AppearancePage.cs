using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Preferences;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Themes
{
	internal sealed class AppearancePage : PageControl
	{
		public event EventHandler? CardThemeChanged;

		private Label _appearanceStatus;

		private Button _restartButton;

		public void BuildLayout()
		{
			var page = PageLayout(Constants.Appearance);
			var body = Stack(
				new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Absolute, 152), new RowStyle(SizeType.Absolute, 46),
				new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Percent, 100));

			// Each panel is its own radio group.
			var appThemes = new FlowLayoutPanel();
			foreach (var (theme, caption, hint) in new[]
			{
				(AppTheme.Midnight, Constants.AppThemeMidnight, Constants.AppThemeMidnightHint),
				(AppTheme.Daylight, Constants.AppThemeDaylight, Constants.AppThemeDaylightHint),
				(AppTheme.Emerald, Constants.AppThemeEmerald, Constants.AppThemeEmeraldHint)
			})
			{
				var option = new AppThemeOption(theme, caption) { Checked = theme == UiTheme.Theme };
				option.CheckedChanged += OnAppThemeChecked;
				AddThemeOption(appThemes, option, hint);
			}

			var cardThemes = new FlowLayoutPanel { AutoScroll = true };
			foreach (var (theme, caption, hint) in new[]
			{
				(CardTheme.Old, Constants.CardThemeOld, Constants.CardThemeOldHint),
				(CardTheme.Classic, Constants.CardThemeClassic, Constants.CardThemeClassicHint),
				(CardTheme.Blueprint, Constants.CardThemeBlueprint, Constants.CardThemeBlueprintHint),
				(CardTheme.Royal, Constants.CardThemeRoyal, Constants.CardThemeRoyalHint)
			})
			{
				var option = new CardThemeOption(theme, caption) { Checked = theme == CardStyle.Theme };
				option.CheckedChanged += OnCardThemeChecked;
				AddThemeOption(cardThemes, option, hint);
			}

			var restart = new FlowLayoutPanel { WrapContents = false };
			_restartButton = new DarkButton { Text = Constants.RestartToApply, Size = new Size(200, 38), Visible = false, Margin = new Padding(0, 0, 12, 0) };
			_restartButton.Click += (_, _) => Application.Restart();
			_appearanceStatus = new Label { Font = UiTheme.Small, ForeColor = UiTheme.Muted, AutoSize = true, Margin = new Padding(0, 9, 0, 0) };
			restart.Controls.AddRange([_restartButton, _appearanceStatus]);

			Put(body, AppearanceHeading(Constants.AppThemeHeading), 0, 0);
			Put(body, appThemes, 0, 1);
			Put(body, restart, 0, 2);
			Put(body, AppearanceHeading(Constants.CardThemeHeading), 0, 3);
			Put(body, cardThemes, 0, 4);
			Put(page, body, 0, 1);
		}

		private static Label AppearanceHeading(string text) =>
			new() { Text = text, Font = UiTheme.Section, ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft };

		private void AddThemeOption(FlowLayoutPanel options, ThemeOption option, string hint)
		{
			option.Size = new Size(180, 140);
			option.Margin = new Padding(0, 0, 12, 10);
			_toolTip.SetToolTip(option, hint);
			options.Controls.Add(option);
		}

		private void OnAppThemeChecked(object sender, EventArgs args)
		{
			if (sender is not AppThemeOption { Checked: true } option) return;

			var saved = ThemePreference.Save(ThemePreference.App, option.Theme);
			_restartButton.Visible = saved && option.Theme != UiTheme.Theme;
			_appearanceStatus.Text = saved
				? string.Empty
				: Constants.ThemeNotSaved;
		}

		private void OnCardThemeChecked(object sender, EventArgs args)
		{
			if (sender is not CardThemeOption { Checked: true } option) return;

			CardStyle.Theme = option.Theme;
			CardThemeChanged?.Invoke(this, EventArgs.Empty);
			_appearanceStatus.Text = ThemePreference.Save(ThemePreference.Card, option.Theme)
				? string.Empty
				: Constants.ThemeNotSaved;
		}
	}
}
