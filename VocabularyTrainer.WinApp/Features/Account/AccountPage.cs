using Common;
using VocabularyTrainer.Client.Core.Models.Auth;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinApp.Features.Shell;
using VocabularyTrainer.WinApp.Preferences;
using VocabularyTrainer.WinApp.Shared;
using VocabularyTrainer.WinApp.Styling;

namespace VocabularyTrainer.WinApp.Features.Account
{
	// Built in code rather than in the designer: layout panels size themselves to the font, so the page
	// stays readable regardless of DPI scaling.
	internal sealed class AccountPage : PageControl, IAccountView
	{
		private readonly WordDeletionPreference _wordDeletionPreference;

		public AccountPage(WordDeletionPreference wordDeletionPreference)
		{
			_wordDeletionPreference = wordDeletionPreference;
			_wordDeletionPreference.Changed += (_, _) => ShowWordDeletionPreference();
		}

		public override void OnPageActivated() => AccountPageEntered?.Invoke(this, EventArgs.Empty);

		private void SaveWordDeletionPreference()
		{
			var saved = _wordDeletionPreference.SetSkip(!_confirmWordDeletionOption.Checked);
			ShowWordDeletionPreference();
			if (!saved) Messages.ShowError(Constants.PreferenceSaveFailed);
		}

		private void ShowWordDeletionPreference() => _confirmWordDeletionOption.Checked = !_wordDeletionPreference.SkipConfirmation;

		private Label _signedInAsValue = null!;

		private TextBox _displayNameTextBox = null!;

		private TextBox _currentPasswordTextBox = null!;

		private TextBox _newPasswordTextBox = null!;

		private TextBox _newPasswordConfirmationTextBox = null!;

		private ListBox _identitiesListBox = null!;

		private TextBox _linkEmailTextBox = null!;

		private TextBox _linkCodeTextBox = null!;

		private CheckBox _confirmWordDeletionOption;

		public event EventHandler? AccountPageEntered;

		public event EventHandler? SaveDisplayNameRequested;

		public event EventHandler? ChangePasswordRequested;

		public event EventHandler? SendLinkEmailCodeRequested;

		public event EventHandler? LinkEmailRequested;

		public event EventHandler? UnlinkIdentityRequested;

		public event EventHandler? SignOutEverywhereRequested;

		public event EventHandler? LogoutRequested;

		public string InputDisplayName => _displayNameTextBox.Text.Trim();

		public string InputCurrentPassword => _currentPasswordTextBox.Text;

		public string InputNewPassword => _newPasswordTextBox.Text;

		public string InputNewPasswordConfirmation => _newPasswordConfirmationTextBox.Text;

		public string InputLinkEmail => _linkEmailTextBox.Text.Trim();

		public string InputLinkCode => _linkCodeTextBox.Text.Trim();

		public int? SelectedIdentityId => (_identitiesListBox.SelectedItem as IdentityItem)?.Id;

		public void SetCurrentUser(UserModel user)
		{
			_signedInAsValue.Text = user.DisplayName;
			_toolTip.SetToolTip(_signedInAsValue, user.DisplayName);
			_displayNameTextBox.Text = user.DisplayName;
			_wordDeletionPreference.Load(user.Id);
			_confirmWordDeletionOption.Checked = !_wordDeletionPreference.SkipConfirmation;
		}

		public void LoadIdentities(IReadOnlyList<UserIdentityDto> identities)
		{
			_identitiesListBox.Items.Clear();

			foreach (var identity in identities)
			{
				_identitiesListBox.Items.Add(new IdentityItem(identity.Id, FormatIdentity(identity)));
			}
		}

		public void ClearPasswordInputs()
		{
			_currentPasswordTextBox.Clear();
			_newPasswordTextBox.Clear();
			_newPasswordConfirmationTextBox.Clear();
		}

		public void ClearLinkEmailInputs()
		{
			_linkEmailTextBox.Clear();
			_linkCodeTextBox.Clear();
		}

		public void BuildLayout()
		{
			var columns = new TableLayoutPanel
			{
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 1,
				Font = UiTheme.Body,
			};

			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

			columns.Controls.Add(CreateStack(CreateProfileGroup(), CreatePreferencesGroup(), CreatePasswordGroup()), 0, 0);
			columns.Controls.Add(CreateStack(CreateSignInMethodsGroup(), CreateSessionsGroup()), 1, 0);

			var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
			scroll.Controls.Add(columns);
			var page = PageLayout(Constants.AccountTitle);
			Put(page, scroll, 0, 1);
		}

		private Control CreateProfileGroup()
		{
			var grid = CreateGrid();

			_signedInAsValue = new Label { AutoEllipsis = true, Height = 28, Font = UiTheme.Section };
			AddRow(grid, Constants.SignedInAs, _signedInAsValue);

			_displayNameTextBox = new TextBox { MaxLength = ValidationLimits.DisplayNameLength };
			AddRow(grid, Constants.PersonNameLabel, _displayNameTextBox);
			_toolTip.SetToolTip(_displayNameTextBox, string.Format(Constants.DisplayNameHint, ValidationLimits.DisplayNameLength));

			var saveButton = CreateButton(Constants.SaveName, () => SaveDisplayNameRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(saveButton, Constants.SaveNameHint);
			AddButtons(grid, saveButton);

			return CreateGroup(Constants.ProfileGroup, grid);
		}

		private Control CreatePreferencesGroup()
		{
			var grid = CreateGrid();
			_confirmWordDeletionOption = new DarkCheckBox
			{
				Text = Constants.ConfirmWordDeletion,
				AutoSize = true,
				Checked = true,
				Dock = DockStyle.Fill
			};
			_confirmWordDeletionOption.CheckedChanged += (_, _) => SaveWordDeletionPreference();
			grid.Controls.Add(_confirmWordDeletionOption);
			return CreateGroup(Constants.Preferences, grid);
		}

		private Control CreatePasswordGroup()
		{
			var grid = CreateGrid();

			_currentPasswordTextBox = new TextBox { UseSystemPasswordChar = true };
			AddRow(grid, Constants.CurrentPassword, _currentPasswordTextBox);
			_toolTip.SetToolTip(_currentPasswordTextBox, Constants.CurrentPasswordHint);

			_newPasswordTextBox = new TextBox { UseSystemPasswordChar = true };
			AddRow(grid, Constants.NewPassword, _newPasswordTextBox);
			_toolTip.SetToolTip(_newPasswordTextBox, Constants.PasswordRuleHint);

			_newPasswordConfirmationTextBox = new TextBox { UseSystemPasswordChar = true };
			AddRow(grid, Constants.RepeatNewPassword, _newPasswordConfirmationTextBox);
			_toolTip.SetToolTip(_newPasswordConfirmationTextBox, Constants.RepeatNewPasswordHint);

			var changeButton = CreateButton(Constants.ChangePassword, () => ChangePasswordRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(changeButton, Constants.ChangePasswordHint);
			AddButtons(grid, changeButton);

			return CreateGroup(Constants.PasswordGroup, grid);
		}

		private Control CreateSignInMethodsGroup()
		{
			var grid = CreateGrid();

			_identitiesListBox = new ListBox { Height = 52, IntegralHeight = false, HorizontalScrollbar = true };
			grid.Controls.Add(_identitiesListBox);
			_identitiesListBox.Dock = DockStyle.Fill;
			_toolTip.SetToolTip(_identitiesListBox, Constants.IdentitiesHint);

			var removeButton = CreateButton(Constants.RemoveSelected, () => UnlinkIdentityRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(removeButton, Constants.RemoveSelectedHint);
			AddButtons(grid, removeButton);

			_linkEmailTextBox = new TextBox { MaxLength = 254 };
			AddRow(grid, Constants.AddEmail, _linkEmailTextBox);
			_toolTip.SetToolTip(_linkEmailTextBox, Constants.AddEmailHint);

			var sendCodeButton = CreateButton(Constants.SendCode, () => SendLinkEmailCodeRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(sendCodeButton, Constants.SendCodeHint);
			AddButtons(grid, sendCodeButton);

			_linkCodeTextBox = new TextBox { MaxLength = 6 };
			AddRow(grid, Constants.CodeFromEmail, _linkCodeTextBox);
			_toolTip.SetToolTip(_linkCodeTextBox, Constants.CodeFromEmailHint);

			var linkButton = CreateButton(Constants.AddEmail, () => LinkEmailRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(linkButton, Constants.LinkEmailHint);
			AddButtons(grid, linkButton);

			return CreateGroup(Constants.SignInMethodsGroup, grid);
		}

		private Control CreateSessionsGroup()
		{
			var grid = CreateGrid();

			var signOutButton = CreateButton(Constants.SignOut, () => LogoutRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(signOutButton, Constants.SignOutHint);

			var signOutEverywhereButton = CreateButton(Constants.SignOutEverywhere, () => SignOutEverywhereRequested?.Invoke(this, EventArgs.Empty));
			_toolTip.SetToolTip(signOutEverywhereButton, Constants.SignOutEverywhereHint);

			AddButtons(grid, signOutButton, signOutEverywhereButton);

			return CreateGroup(Constants.SessionsGroup, grid);
		}

		// onClick reads the event field at click time; passing the event itself here would capture null.
		private static Button CreateButton(string text, Action onClick)
		{
			var button = new DarkButton
			{
				Text = text,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(10, 4, 10, 4),
			};

			button.Click += (_, _) => onClick();
			return button;
		}

		private static TableLayoutPanel CreateStack(params Control[] groups)
		{
			var stack = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
			};

			stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

			foreach (var group in groups)
			{
				stack.Controls.Add(group);
			}

			return stack;
		}

		private static TableLayoutPanel CreateGrid()
		{
			var grid = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				AutoSize = true,
			};

			grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			return grid;
		}

		private static void AddRow(TableLayoutPanel grid, string caption, Control input)
		{
			var label = new Label
			{
				Text = caption,
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				ForeColor = UiTheme.Muted,
				Font = UiTheme.Small,
			};

			input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
			input.Margin = new Padding(0, 1, 0, 10);
			grid.Controls.Add(label);
			grid.Controls.Add(input);
		}

		private static void AddButtons(TableLayoutPanel grid, params Button[] buttons)
		{
			var row = new FlowLayoutPanel
			{
				AutoSize = true,
				Dock = DockStyle.Fill,
				WrapContents = true,
			};

			row.Controls.AddRange(buttons);
			grid.Controls.Add(row);
		}

		private static Control CreateGroup(string title, Control content)
		{
			var group = new TableLayoutPanel
			{
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 1,
				BackColor = UiTheme.Surface,
				Padding = new Padding(16),
				Margin = new Padding(0, 0, 12, 12),
			};

			group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			group.Controls.Add(new Label { Text = title, Font = UiTheme.Section, AutoSize = true, Margin = new Padding(0, 0, 0, 12) });
			group.Controls.Add(content);
			return group;
		}

		private static string FormatIdentity(UserIdentityDto identity)
		{
			var provider = identity.Provider switch
			{
				IdentityProviders.Email => Constants.EmailLabel,
				IdentityProviders.Phone => Constants.PhoneLabel,
				IdentityProviders.Telegram => "Telegram",
				IdentityProviders.Google => "Google",
				IdentityProviders.Apple => "Apple",
				IdentityProviders.Facebook => "Facebook",
				_ => identity.Provider,
			};

			return $"{provider}: {identity.ProviderKey}";
		}

		private sealed class IdentityItem(int id, string text)
		{
			public int Id => id;
			public override string ToString() => text;
		}
	}
}
