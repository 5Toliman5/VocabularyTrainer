using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.Domain.Entities;
using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;

namespace VocabularyTrainer.DataAccess.Repositories
{
	// Due cards first, then new ones up to the deck's daily limit. An algorithm adds its table and how it saves.
	public abstract class ScheduledParamsRepository<TParams>(IVocabularyTrainerDbContext dbContext)
		: IScheduledParamsRepository<TParams> where TParams : class, IScheduledCardState
	{
		protected IVocabularyTrainerDbContext DbContext { get; } = dbContext;

		// Names the algorithm in the review history and in error messages.
		protected abstract string AlgorithmCode { get; }

		protected abstract DbSet<TParams> States { get; }

		// Updates the card's row and returns how many rows there were.
		protected abstract Task<int> UpdateAsync(IQueryable<TParams> row, TParams @params);

		public async Task<List<int>> GetDueIdsAsync(int userId, int dictionaryId, int limit, DateTime dayStartUtc, TargetKind target)
		{
			try
			{
				var states = States;
				var ids = await Due(userId, dictionaryId, target)
					.OrderBy(w => states.Where(p => p.WordId == w.Id && p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault())
					.ThenBy(w => w.Id)
					.Take(limit)
					.Select(w => w.Id)
					.ToListAsync();

				if (ids.Count == limit) return ids;

				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc, target);
				var newIds = await New(userId, dictionaryId, target)
					.OrderBy(w => w.Id)
					.Take(Math.Min(allowed, limit - ids.Count))
					.Select(w => w.Id)
					.ToListAsync();

				ids.AddRange(newIds);
				return ids;
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to load {AlgorithmCode} candidate ids.", ex);
			}
		}

		public async Task<(int Due, int New)> GetQueueCountsAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
		{
			try
			{
				var due = await Due(userId, dictionaryId, target).CountAsync();
				var allowed = await GetNewAllowanceAsync(userId, dictionaryId, dayStartUtc, target);
				var fresh = await New(userId, dictionaryId, target).CountAsync();

				return (due, Math.Min(allowed, fresh));
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to count {AlgorithmCode} candidates.", ex);
			}
		}

		public async Task<List<int>> GetEarlyIdsAsync(int userId, int dictionaryId, int limit, int afterWordId, TargetKind target)
		{
			try
			{
				return await Owned(userId, dictionaryId, target)
					.Where(word => word.Id > afterWordId)
					.OrderBy(word => word.Id)
					.Take(limit)
					.Select(word => word.Id)
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to load {AlgorithmCode} candidate ids.", ex);
			}
		}

		public async Task<DateTime?> GetNextDueAtAsync(int userId, int dictionaryId, TargetKind target)
		{
			try
			{
				var states = States;

				return await Owned(userId, dictionaryId, target)
					.MinAsync(w => states.Where(p => p.WordId == w.Id && p.TargetKind == target).Select(p => p.NextDueAt).FirstOrDefault());
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to load the next {AlgorithmCode} review date.", ex);
			}
		}

		public async Task<List<DateTime>> GetDueDatesAsync(int userId, int dictionaryId, DateTime untilUtc, TargetKind target)
		{
			try
			{
				var states = States;

				return await Owned(userId, dictionaryId, target)
					.SelectMany(w => states.Where(p => p.WordId == w.Id && p.TargetKind == target && p.NextDueAt <= untilUtc))
					.Select(p => p.NextDueAt!.Value)
					.ToListAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to load {AlgorithmCode} due dates.", ex);
			}
		}

		public async Task<TParams?> GetAsync(int wordId, TargetKind target)
		{
			try
			{
				return await Row(wordId, target).AsNoTracking().SingleOrDefaultAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to load {AlgorithmCode} params.", ex);
			}
		}

		public async Task UpsertAsync(TParams @params)
		{
			try
			{
				if (await UpdateAsync(Row(@params.WordId, @params.TargetKind), @params) > 0) return;

				States.Add(@params);

				await DbContext.SaveChangesAsync();
			}
			catch (Exception ex) when (ex is DbException or DbUpdateException)
			{
				throw new DatabaseException($"Failed to upsert {AlgorithmCode} params.", ex);
			}
		}

		public async Task DeleteAsync(int wordId, TargetKind target)
		{
			try
			{
				await Row(wordId, target).ExecuteDeleteAsync();
			}
			catch (DbException ex)
			{
				throw new DatabaseException($"Failed to delete {AlgorithmCode} params.", ex);
			}
		}

		private IQueryable<TParams> Row(int wordId, TargetKind target)
		{
			return States.Where(p => p.WordId == wordId && p.TargetKind == target);
		}

		private IQueryable<Word> Owned(int userId, int dictionaryId, TargetKind target)
		{
			return DbContext.Words.AsNoTracking()
				.Where(w => w.UserId == userId && w.DictionaryId == dictionaryId)
				.For(DbContext, target);
		}

		private IQueryable<Word> Due(int userId, int dictionaryId, TargetKind target)
		{
			var nowUtc = DateTime.UtcNow;
			var states = States;

			return Owned(userId, dictionaryId, target)
				.Where(w => states.Any(p => p.WordId == w.Id && p.TargetKind == target && p.NextDueAt <= nowUtc));
		}

		private IQueryable<Word> New(int userId, int dictionaryId, TargetKind target)
		{
			var states = States;

			return Owned(userId, dictionaryId, target)
				.Where(w => !states.Any(p => p.WordId == w.Id && p.TargetKind == target));
		}

		private async Task<int> GetNewAllowanceAsync(int userId, int dictionaryId, DateTime dayStartUtc, TargetKind target)
		{
			var perDay = await DbContext.Dictionaries
				.Where(d => d.Id == dictionaryId && d.UserId == userId)
				.Select(d => d.NewWordsPerDay)
				.SingleOrDefaultAsync();

			var code = AlgorithmCode;
			var introduced = await DbContext.TrainingReviews
				.Where(r => r.UserId == userId && r.DictionaryId == dictionaryId && r.ReviewedAt >= dayStartUtc)
				.Of(target)
				.Where(r => r.AlgorithmCode == code && r.PreviousState == AlgorithmStates.None)
				.Select(r => r.WordId)
				.Distinct()
				.CountAsync();

			return Math.Max(0, perDay - introduced);
		}
	}
}
