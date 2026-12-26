using Common;
using Common.Extensions;
using Common.Wrappers;
using VocabularyTrainer.Client.Core.Models;

namespace VocabularyTrainer.Client.Core.Services
{
	public class WordTrainerService(IWordsClient wordsClient, ITrainingClient trainingClient)
		: IWordTrainerService
	{
		private readonly TrainingSession _session = new();

		public bool SetScope(DictionaryScope scope)
		{
			var session = _session;

			if (session.Scope == scope)
			{
				return false;
			}

			session.Scope = scope;
			session.EarlyBatch = false;
			session.Words.Clear();
			session.Answered.Clear();
			session.CurrentWord = null;
			return true;
		}

		public void ResetWords()
		{
			_session.Words.Clear();
			_session.Answered.Clear();
			_session.CurrentWord = null;
			_session.EarlyBatch = false;
		}

		public int GetWordsCount() => _session.Words.Count;

		public async Task LoadWordsAsync()
		{
			var session = _session;

			var batch = await trainingClient.GetCandidatesAsync(
				session.Scope,
				WordConstants.DefaultCandidateBatchSize
			);

			session.Words.Clear();
			session.Words.AddRange(batch);
		}

		public WordDto? GetCurrentWord() => _session.CurrentWord;

		public WordDto? PeekNextWord() => _session.Words.Skip(_session.CurrentWord is null ? 0 : 1).FirstOrDefault();

		public async Task StartEarlyPracticeAsync()
		{
			const int pageSize = ValidationLimits.MaxCandidateLimit;
			List<WordDto> batch = [];
			var afterWordId = 0;

			while (true)
			{
				var page = await trainingClient.GetCandidatesAsync(_session.Scope, pageSize, includeEarly: true, afterWordId);
				batch.AddRange(page);
				if (page.Count < pageSize) break;

				afterWordId = page[^1].Id;
			}

			_session.Words.Clear();
			_session.Words.AddRange(batch);
			_session.CurrentWord = null;
			_session.EarlyBatch = true;
		}

		public Task<TrainingStatus> GetStatusAsync() => trainingClient.GetStatusAsync(_session.Scope);

		public bool CanUndo => _session.Answered.Count > 0;

		public async Task<Result> UndoReviewAsync()
		{
			var session = _session;

			if (!session.Answered.TryPeek(out var answered)) return Result.Success();

			var result = await trainingClient.UndoReviewAsync(answered.ReviewId);

			if (!result.Successful)
			{
				// Nothing further back can be undone either.
				session.Answered.Clear();
				return result;
			}

			session.Answered.Pop();

			if (answered.Requeued)
			{
				var copy = session.Words.LastIndexOf(answered.Card);
				if (copy >= 0) session.Words.RemoveAt(copy);
			}

			session.Words.Remove(answered.Card);

			session.Words.Insert(0, answered.Card);
			session.CurrentWord = answered.Card;
			session.ReviewId = Guid.NewGuid();

			return result;
		}

		public async Task<WordDto?> GetNewWordAsync()
		{
			var session = _session;

			if (session.CurrentWord is not null)
			{
				session.Words.Remove(session.CurrentWord);
				session.CurrentWord = null;
			}

			if (session.Words.IsNullOrEmpty())
			{
				if (session.EarlyBatch)
				{
					session.EarlyBatch = false;
					return null;
				}

				await LoadWordsAsync();
			}

			if (session.Words.IsNullOrEmpty())
			{
				session.CurrentWord = null;
				return null;
			}

			var nextWord = session.Words[0];
			session.CurrentWord = nextWord;
			session.ReviewId = Guid.NewGuid();
			return nextWord;
		}

		public async Task<Result> AddWordAsync(AddWordRequest request)
		{
			var result = await wordsClient.AddAsync(request);

			if (!result.Successful)
			{
				return Result.Failure(result);
			}

			if (_session.Scope.IsAll || _session.Scope.DictionaryId == request.DictionaryId)
			{
				_session.Words.Clear();
			}

			return Result.Success();
		}

		public async Task<Result> ReviewCurrentWordAsync(ReviewGrade grade)
		{
			var session = _session;
			var card = session.CurrentWord;

			if (card is null)
			{
				return Result.Success();
			}

			var request = new ReviewWordRequest(card.Id, card.DictionaryId, grade, session.ReviewId);

			var result = await trainingClient.ApplyReviewAsync(request);

			if (!result.Successful) return result;

			// A forgotten SM-2 card is due tomorrow, but should be seen again in this batch.
			var requeue = card.AlgorithmCode == AlgorithmCodes.Sm2 && grade == ReviewGrade.Again;

			if (requeue) session.Words.Add(card);

			session.Answered.Push(new AnsweredCard(card, session.ReviewId, requeue));

			return result;
		}

		public async Task<Result> DeleteCurrentWordAsync()
		{
			var session = _session;

			if (session.CurrentWord is null)
			{
				return Result.Success();
			}

			var result = await wordsClient.DeleteAsync(session.CurrentWord.Id);

			if (!result.Successful && result.ErrorKind != ResultErrorKind.NotFound) return result;

			session.Words.Remove(session.CurrentWord);
			session.CurrentWord = null;

			return Result.Success();
		}
	}
}
