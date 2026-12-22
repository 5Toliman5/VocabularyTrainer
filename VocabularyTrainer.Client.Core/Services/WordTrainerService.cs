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
			session.Words.Clear();
			session.CurrentWord = null;
			return true;
		}

		public void ResetWords()
		{
			_session.Words.Clear();
			_session.CurrentWord = null;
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

			return await trainingClient.ApplyReviewAsync(request);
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
