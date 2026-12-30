using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.WinForms.Features.Training;
using VocabularyTrainer.WinForms.Features.Training.Table;
using VocabularyTrainer.WinForms.Features.Words;
using VocabularyTrainer.WinForms.Shared;
using VocabularyTrainer.WinForms.Styling;

namespace VocabularyTrainer.WinForms.Tests.UiTests
{
	public class TableAndDialogTests
	{
		[WinFormsFact]
		public void TrainingMessage_UsesSeparateScrollableControlAndHidesForNextCard()
		{
			using var table = new Table();
			var message = string.Join(Environment.NewLine, Enumerable.Repeat("Training status", 40));
			table.Deck.ShowMessage(message);
			var status = table.Deck.Controls.Find("TrainingMessage", true).OfType<TextBox>().Single();

			Assert.True(status.Visible);
			Assert.True(status.ReadOnly);
			Assert.Equal(ScrollBars.Vertical, status.ScrollBars);
			Assert.Equal(message, status.Text);
			Assert.False(table.Translation.Visible);

			table.Deck.Size = new Size(420, 250);
			Assert.True(status.Parent.Right <= table.Deck.ClientSize.Width);
			Assert.True(status.Parent.Bottom <= table.Deck.ClientSize.Height);

			table.Word.Text = "word";
			table.Deck.DrawWord(animate: false);
			Assert.False(status.Visible);
			Assert.True(table.Word.Visible);

			table.Deck.ShowMessage(message);
			table.Deck.Clear();
			Assert.False(status.Visible);
		}

		[WinFormsFact]
		public void DiscardPile_RestoresOlderCardsAfterUndoBeyondVisibleLimit()
		{
			using var pile = new DiscardPile();
			for (var index = 0; index < 8; index++)
			{
				pile.Add(Color.FromArgb(30 + index * 20, 70, 120));
			}

			using var expected = DrawPile(pile);
			for (var index = 0; index < 4; index++)
			{
				pile.Add(Color.IndianRed);
			}

			for (var index = 0; index < 4; index++)
			{
				pile.RemoveLast();
			}

			Assert.Equal(8, pile.Count);
			using var restored = DrawPile(pile);
			using var expectedBytes = new MemoryStream();
			using var restoredBytes = new MemoryStream();
			expected.Save(expectedBytes, System.Drawing.Imaging.ImageFormat.Png);
			restored.Save(restoredBytes, System.Drawing.Imaging.ImageFormat.Png);
			Assert.Equal(expectedBytes.ToArray(), restoredBytes.ToArray());
		}

		[WinFormsFact]
		public void DiscardPile_RefreshesCachedImageWhenCardsChange()
		{
			using var pile = new DiscardPile();
			pile.Add(Color.SteelBlue);
			using var first = DrawPile(pile);
			pile.Add(Color.IndianRed);
			using var second = DrawPile(pile);
			pile.RemoveLast();
			using var restored = DrawPile(pile);
			pile.Clear();
			using var empty = DrawPile(pile);

			Assert.NotEqual(first.GetPixel(200, 150), second.GetPixel(200, 150));
			Assert.Equal(first.GetPixel(200, 150), restored.GetPixel(200, 150));
			Assert.Equal(0, empty.GetPixel(200, 150).A);
		}

		private static Bitmap DrawPile(DiscardPile pile)
		{
			var bitmap = new Bitmap(400, 300);
			using var graphics = Graphics.FromImage(bitmap);
			pile.Draw(graphics, new RectangleF(120, 100, 160, 100), new RectangleF(10, 100, 160, 100), 1, null);
			return bitmap;
		}

		[WinFormsTheory]
		[InlineData((int)CardTheme.Old)]
		[InlineData((int)CardTheme.Classic)]
		[InlineData((int)CardTheme.Blueprint)]
		[InlineData((int)CardTheme.Royal)]
		public async Task Deck_PaintsEveryCardStateInEveryTheme(int theme)
		{
			var previous = CardStyle.Theme;
			CardStyle.Theme = (CardTheme)theme;

			try
			{
				using var table = new Table();
				var deck = table.Deck;

				deck.SetDeckAppearance("English", Color.SteelBlue, mixed: false);
				deck.SetRemaining(12);
				table.Paint();

				table.Word.Text = "a rather long word that has to wrap onto several lines of the card";
				deck.DrawWord(animate: true);
				table.Paint();
				deck.FinishAnimation();

				table.Translation.Text = "дом";
				deck.Reveal(animate: true);
				table.Paint();
				deck.FinishAnimation();
				Assert.True(deck.ShowingTranslation);

				deck.Flip();
				table.Paint();
				deck.FinishAnimation();
				Assert.False(deck.ShowingTranslation);

				var discarded = deck.DiscardAsync(animate: true);
				table.Paint();
				deck.FinishAnimation();
				await discarded;
				Assert.True(deck.HasDiscard);

				deck.DrawWord(animate: false);
				var withdrawn = deck.WithdrawAsync(animate: true);
				table.Paint();
				deck.FinishAnimation();
				await withdrawn;

				deck.TakeBack();
				deck.DrawWord(animate: true);
				table.Paint();
				deck.FinishAnimation();
				Assert.False(deck.HasDiscard);

				await deck.DiscardAsync(animate: false);
				deck.DrawWord(animate: false);
				var torn = deck.TearAsync(animate: true);
				table.Paint();
				deck.FinishAnimation();
				await torn;

				var recycled = deck.RecycleAsync(animate: true);
				table.Paint();
				deck.FinishAnimation();
				await recycled;
				Assert.False(deck.HasDiscard);

				deck.ShowMessage("Training status");
				table.Paint();
				deck.Clear();
				deck.ResetTable();
				table.Paint();
			}
			finally
			{
				CardStyle.Theme = previous;
			}
		}

		[WinFormsFact]
		public void Deck_OpensTheDeckPickerByClickOrKeyboard()
		{
			using var table = new Table();
			var clicks = 0;
			table.Deck.DeckClicked += (_, _) => clicks++;
			var center = Center(table.Geometry.Deck);

			Invoke(table.Deck, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, center.X, center.Y, 0));
			Invoke(table.Deck, "OnKeyDown", new KeyEventArgs(Keys.Space));
			table.Deck.SetDeckSelectionEnabled(false);
			Invoke(table.Deck, "OnKeyDown", new KeyEventArgs(Keys.Enter));

			Assert.Equal(2, clicks);
		}

		[WinFormsFact]
		public void Deck_DraggingTheCardDiscardsOrDeletesIt()
		{
			using var table = new Table();
			var discarded = 0;
			var deleted = 0;
			table.Deck.DiscardDropped += (_, _) => discarded++;
			table.Deck.DeleteDropped += (_, _) => deleted++;
			table.Word.Text = "word";
			table.Deck.DrawWord(animate: false);

			Drag(table, Center(table.Geometry.Discard));
			Drag(table, Center(table.Geometry.DeleteHitArea()));

			Assert.Equal(1, discarded);
			Assert.Equal(1, deleted);
		}

		[WinFormsFact]
		public void Deck_ADoubleClickOnTheLeftHalfIsReported()
		{
			using var table = new Table();
			var doubles = 0;
			table.Deck.CardMouseDoubleClick += (_, _) => doubles++;
			table.Deck.DrawWord(animate: false);
			var card = table.Geometry.Card;
			var point = new Point((int)card.Left + 20, (int)card.Top + 20);
			var click = new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0);

			for (var i = 0; i < 2; i++)
			{
				Invoke(table.Deck, "OnMouseDown", click);
				Invoke(table.Deck, "OnMouseUp", click);
			}

			Assert.Equal(1, doubles);
		}

		[WinFormsFact]
		public void SavedCardAnimation_DrawsEveryPhase()
		{
			using var backdrop = new Bitmap(600, 400);
			using var editor = new Bitmap(300, 180);
			using var animation = new CardSavedAnimation("a word far too long for the face of the card",
				backdrop, editor, new Rectangle(250, 100, 300, 180), new Rectangle(20, 100, 180, 140)) { Size = backdrop.Size };
			using var frame = new Bitmap(600, 400);
			using var graphics = Graphics.FromImage(frame);

			foreach (var progress in new[] { 0f, .25f, .5f, .6f, .77f, .85f, 1f })
			{
				animation.DrawFrame(graphics, progress);
			}

			Assert.NotEqual(0, frame.GetPixel(350, 150).A);
		}

		[WinFormsTheory]
		[InlineData(AlgorithmCodes.Fsrs, "English", false)]
		[InlineData(AlgorithmCodes.WeightBased, "English", false)]
		[InlineData(null, null, true)]
		public void HelpDialog_IsBuiltForEveryAlgorithm(string algorithm, string deck, bool mixed)
		{
			using var dialog = new TrainingHelpDialog(algorithm, deck, mixed);

			Show(dialog);

			Assert.NotEmpty(dialog.Controls);
		}

		[WinFormsTheory]
		[InlineData(null, true)]
		[InlineData("house", false)]
		public void ConfirmationDialog_IsBuilt(string word, bool allowSkip)
		{
			using var dialog = new ConfirmationDialog("Title", "Message", "Yes", word, allowSkip);

			Show(dialog);

			Assert.False(dialog.SkipFutureConfirmations);
		}

		[WinFormsFact]
		public void DeckPicker_ReturnsTheClickedDeck()
		{
			using var dialog = new DeckPickerDialog(
				[new(null, "All decks", "everything", Color.Gray, 10), new(7, "English", "en", Color.Teal, 3)], selectedId: null);
			Show(dialog);
			var tile = Descendants(dialog).OfType<Button>().First(button => button.GetType().Name == "DeckTile"
				&& button.AccessibleName?.Contains("English") == true);

			tile.PerformClick();

			Assert.Equal(7, dialog.SelectedDeckId);
			Assert.Equal(DialogResult.OK, dialog.DialogResult);
		}

		[WinFormsFact]
		public void DatePicker_PaintsBothCheckedAndUnchecked()
		{
			using var form = new Form();
			var picker = new DarkDateTimePicker { ShowCheckBox = true };
			form.Controls.Add(picker);
			Show(form);
			using var bitmap = new Bitmap(picker.Width, picker.Height);

			foreach (var isChecked in new[] { true, false })
			{
				picker.Checked = isChecked;
				picker.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
			}

			Assert.False(picker.Checked);
		}

		private static void Drag(Table table, Point target)
		{
			var start = Center(table.Geometry.Card);

			Invoke(table.Deck, "OnCardMouseDown", table.Deck, Mouse(start));
			Invoke(table.Deck, "OnCardMouseMove", table.Deck, Mouse(target));
			table.Paint();
			Invoke(table.Deck, "OnCardMouseUp", table.Deck, Mouse(target));
		}

		private static MouseEventArgs Mouse(Point point) => new(MouseButtons.Left, 1, point.X, point.Y, 0);

		private static Point Center(RectangleF area) =>
			new((int)(area.X + area.Width / 2), (int)(area.Y + area.Height / 2));

		private static void Invoke(object target, string method, params object[] arguments) =>
			target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, arguments);

		private static void Show(Form form)
		{
			form.StartPosition = FormStartPosition.Manual;
			form.Location = new Point(-4000, -4000);
			form.ShowInTaskbar = false;
			form.Show();
			using var bitmap = new Bitmap(form.Width, form.Height);
			form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
		}

		private static IEnumerable<Control> Descendants(Control root) =>
			root.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));

		private sealed class Table : IDisposable
		{
			private readonly Form _form = new() { ClientSize = new Size(900, 500) };

			public Table()
			{
				Deck = new FlashcardDeck(Word, Translation) { Dock = DockStyle.Fill };
				_form.Controls.Add(Deck);
				Show(_form);
			}

			public TrainingTextBox Word { get; } = new();
			public TrainingTextBox Translation { get; } = new();
			public FlashcardDeck Deck { get; }
			public TableGeometry Geometry => new(Deck.ClientSize, Deck.DeviceDpi / 96f);

			public void Paint()
			{
				using var bitmap = new Bitmap(Deck.Width, Deck.Height);
				Deck.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
			}

			public void Dispose() => _form.Dispose();
		}
	}
}
