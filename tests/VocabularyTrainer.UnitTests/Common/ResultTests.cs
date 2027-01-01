using global::Common.Extensions;
using global::Common.Wrappers;

namespace VocabularyTrainer.UnitTests.CommonTests;

public class ResultTests
{
	[Fact]
	public void Success_HasNoError()
	{
		var result = Result.Success();

		Assert.True(result.Successful);
		Assert.Equal(string.Empty, result.ErrorMessage);
		Assert.Equal(ResultErrorKind.Unknown, result.ErrorKind);
		Assert.Null(result.ErrorCode);
	}

	[Fact]
	public void SuccessWithValue_CarriesValue()
	{
		var result = Result<int>.Success(42);

		Assert.True(result.Successful);
		Assert.Equal(42, result.Value);
	}

	[Fact]
	public void Failure_DefaultsToUnknownWithoutCode()
	{
		var result = Result.Failure("boom");

		Assert.False(result.Successful);
		Assert.Equal("boom", result.ErrorMessage);
		Assert.Equal(ResultErrorKind.Unknown, result.ErrorKind);
		Assert.Null(result.ErrorCode);
	}

	[Fact]
	public void Failure_FromSource_CopiesMessageKindAndCode()
	{
		var source = Result.Failure("taken", ResultErrorKind.Conflict, "x.taken");

		var copy = Result<string>.Failure(source);

		Assert.False(copy.Successful);
		Assert.Equal("taken", copy.ErrorMessage);
		Assert.Equal(ResultErrorKind.Conflict, copy.ErrorKind);
		Assert.Equal("x.taken", copy.ErrorCode);
		Assert.Null(copy.Value);
	}

	[Theory]
	[InlineData(null, true)]
	[InlineData(new int[0], true)]
	[InlineData(new[] { 1 }, false)]
	public void IsNullOrEmpty_Array(int[]? values, bool expected)
	{
		Assert.Equal(expected, global::Common.Extensions.CollectionExtensions.IsNullOrEmpty(values!));
	}

	[Fact]
	public void IsNullOrEmpty_CollectionAndEnumerable()
	{
		ICollection<int>? noCollection = null;
		IEnumerable<int>? noSequence = null;

		Assert.True(noCollection.IsNullOrEmpty());
		Assert.True(((ICollection<int>)new List<int>()).IsNullOrEmpty());
		Assert.False(((ICollection<int>)new List<int> { 1 }).IsNullOrEmpty());
		Assert.True(noSequence.IsNullOrEmpty());
		Assert.True(Enumerable.Empty<int>().Where(x => x > 0).IsNullOrEmpty());
		Assert.False(Enumerable.Range(1, 2).IsNullOrEmpty());
	}
}
