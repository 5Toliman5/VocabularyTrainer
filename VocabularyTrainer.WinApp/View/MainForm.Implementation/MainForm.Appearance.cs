using VocabularyTrainer.WinApp.Infrastructure;
using VocabularyTrainer.WinApp.View;

namespace VocabularyTrainer.WinApp
{
	public partial class MainForm
	{
		private Label _appearanceStatus;
		private Button _restartButton;

		private void BuildAppearanceLayout()
		{
			var page = PageLayout(AppearancePage);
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
			_restartButton.Click += (_, _) => RestartApplication();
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
			ApplyCardTheme();
			_appearanceStatus.Text = ThemePreference.Save(ThemePreference.Card, option.Theme)
				? string.Empty
				: Constants.ThemeNotSaved;
		}

		private void ApplyCardTheme()
		{
			_trainingDeck.ApplyTheme();
			ApplyEditorTheme();
			_cardEditorHost.ResetSurface();
		}

		private void ApplyEditorTheme()
		{
			if (_cardEditorHost is null) return;

			var palette = CardStyle.Palette;
			WordToLearnLabel.ForeColor = palette.Label;
			TranslationsLabel.ForeColor = palette.Label;
			PinTranslationsButton.BackColor = palette.WordPaper;
			PinTranslationsButton.ForeColor = palette.WordInk;
			StyleEditorButton(AddMoreInfoButton);
			ApplyInputTheme(InputWordTextBox, palette.WordInk);
			foreach (var row in GetTranslationRows())
			{
				ApplyInputTheme(row.TextBox, palette.TranslationInk);
				row.Combo.BackColor = palette.Field;
				row.Combo.ForeColor = palette.WordInk;

			}

			_cardEditorHost.Invalidate(true);
		}

		private static void ApplyInputTheme(TextBox input, Color ink)
		{
			input.ForeColor = ink;
			input.BackColor = CardStyle.Palette.Field;
			if (input.Parent is DeckInputFrame frame) frame.Invalidate();
		}

		private static void StyleEditorButton(Button button)
		{
			button.EnabledChanged -= ColorEditorButton;
			button.EnabledChanged += ColorEditorButton;
			ColorEditorButton(button, EventArgs.Empty);
		}

		// The buttons are already styled by UiTheme; this only repaints them for the card theme.
		private static void ColorEditorButton(object sender, EventArgs args)
		{
			var button = (Button)sender;
			var old = CardStyle.Theme == CardTheme.Old;

			button.BackColor = old
				? Color.FromArgb(98, 74, 48)
				: button.Enabled ? UiTheme.Surface : UiTheme.Canvas;
			button.ForeColor = old
				? CardStyle.Palette.Field
				: button.Enabled ? UiTheme.Ink : UiTheme.Muted;
			button.FlatAppearance.BorderColor = old
				? CardStyle.Palette.Edge
				: UiTheme.Border;
			button.FlatAppearance.MouseOverBackColor = old
				? Color.FromArgb(118, 90, 58)
				: UiTheme.AlternateSurface;
			button.FlatAppearance.MouseDownBackColor = old
				? Color.FromArgb(76, 56, 36)
				: UiTheme.Selected;
		}
	}
}
