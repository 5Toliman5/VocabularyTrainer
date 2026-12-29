using VocabularyTrainer.WinForms.Features.Shell;
using VocabularyTrainer.WinForms.Preferences;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Themes
{
	// Inside the namespace: VocabularyTrainer.Application, which the local client brings, would win otherwise.
	using Application = System.Windows.Forms.Application;

	internal sealed class AppearancePage : PageControl
	{
		public event EventHandler? CardThemeChanged;

		private Label _appearanceStatus;

		private Button _restartButton;

		private bool _themeNeedsRestart;

		private bool _languageNeedsRestart;

		public void BuildLayout()
		{
			var page = PageLayout(Constants.Appearance);
			var body = Stack(
				new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Absolute, 152),
				new RowStyle(SizeType.Absolute, 34), new RowStyle(SizeType.Absolute, 152),
				new RowStyle(SizeType.Absolute, 40), new RowStyle(SizeType.Absolute, 46),
				new RowStyle(SizeType.Percent, 100));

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
			Put(body, AppearanceHeading(Constants.CardThemeHeading), 0, 2);
			Put(body, cardThemes, 0, 3);
			var language = new FlowLayoutPanel { WrapContents = false };
			var languageHeading = AppearanceHeading(Constants.LanguageHeading);
			languageHeading.AutoSize = true;
			languageHeading.Margin = new Padding(0, 6, 12, 0);
			language.Controls.AddRange([languageHeading, CreateLanguageSelector()]);
			Put(body, language, 0, 4);
			Put(body, restart, 0, 5);
			Put(page, body, 0, 1);
		}

		private ComboBox CreateLanguageSelector()
		{
			var selector = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(0, 6, 0, 0), AccessibleName = Constants.LanguageHeading };

			// Each language is listed under its own name, in the order of AppLanguage.
			selector.Items.AddRange(["English", "Русский", "Deutsch"]);
			selector.SelectedIndex = (int)LanguagePreference.Current;
			selector.SelectedIndexChanged += OnLanguageSelected;
			_toolTip.SetToolTip(selector, Constants.LanguageHint);

			return selector;
		}

		private void OnLanguageSelected(object? sender, EventArgs args)
		{
			if (sender is not ComboBox selector) return;

			var language = (AppLanguage)selector.SelectedIndex;
			var saved = LanguagePreference.Save(language);

			_languageNeedsRestart = saved && language != LanguagePreference.Current;
			ShowSaveResult(saved, Constants.LanguageNotSaved);
		}

		private void ShowSaveResult(bool saved, string failure)
		{
			_restartButton.Visible = _themeNeedsRestart || _languageNeedsRestart;
			_appearanceStatus.Text = saved
				? string.Empty
				: failure;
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
			_themeNeedsRestart = saved && option.Theme != UiTheme.Theme;
			ShowSaveResult(saved, Constants.ThemeNotSaved);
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
