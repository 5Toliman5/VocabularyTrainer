using VocabularyTrainer.WinForms.Features.Themes;
using VocabularyTrainer.WinForms.Features.Words;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Features.Shell
{
	partial class MainForm
	{
		private System.ComponentModel.IContainer components;

		protected override void Dispose(bool disposing)
		{
			if (disposing) components?.Dispose();
			base.Dispose(disposing);
		}

		private void InitializeComponent()
		{
			components = new System.ComponentModel.Container();
			var resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
			SuspendLayout();

			AutoScaleDimensions = new SizeF(96F, 96F);
			AutoScaleMode = AutoScaleMode.Dpi;
			UiTheme.StyleForm(this);
			ClientSize = new Size(1080, 660);
			UiTheme.SetMinimumSize(this, new Size(960, 560));
			StartPosition = FormStartPosition.CenterScreen;
			Icon = (Icon)resources.GetObject("$this.Icon");
			Name = "MainForm";
			Text = Constants.AppTitle;

			MainTabControl = new PageTabs { Name = nameof(MainTabControl), Dock = DockStyle.Fill, TabStop = false };
			TrainYourselfPage = new TabPage(Constants.TrainingTitle) { Name = nameof(TrainYourselfPage) };
			MyDictionariesPage = new TabPage(Constants.MyDecks) { Name = nameof(MyDictionariesPage) };
			MyWordsPage = new TabPage(Constants.MyWordsTitle) { Name = nameof(MyWordsPage) };
			UserPage = new TabPage(Constants.AccountTitle) { Name = nameof(UserPage) };
			AppearancePage = new TabPage(Constants.Appearance) { Name = nameof(AppearancePage) };
			MainTabControl.TabPages.AddRange([TrainYourselfPage, MyDictionariesPage, MyWordsPage, AppearancePage, UserPage]);
		}

		private PageTabs MainTabControl;
		private TabPage TrainYourselfPage;
		private TabPage MyDictionariesPage;
		private TabPage MyWordsPage;
		private TabPage UserPage;
		private TabPage AppearancePage;
	}
}
