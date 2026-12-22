namespace Common.Wrappers
{
	public interface IResult
	{
		bool Successful { get; }
		string ErrorMessage { get; }
		ResultErrorKind ErrorKind { get; }
		string? ErrorCode { get; }
	}

	public abstract class ResultBase<T> : IResult
		where T : ResultBase<T>, new()
	{
		public bool Successful { get; protected init; }
		public string ErrorMessage { get; protected init; } = string.Empty;
		public ResultErrorKind ErrorKind { get; protected init; }
		public string? ErrorCode { get; protected init; }

		public static T Success()
		{
			return new T { Successful = true };
		}

		public static T Failure(string errorMessage, ResultErrorKind kind = ResultErrorKind.Unknown, string? code = null)
		{
			return new T { Successful = false, ErrorMessage = errorMessage, ErrorKind = kind, ErrorCode = code };
		}

		public static T Failure(IResult source)
		{
			return Failure(source.ErrorMessage, source.ErrorKind, source.ErrorCode);
		}
	}

	public class Result : ResultBase<Result>
	{
	}

	public interface IResult<T> : IResult
	{
		T Value { get; }
	}

	public class Result<T> : ResultBase<Result<T>>, IResult<T>
	{
		public T Value { get; private set; } = default!;

		public static Result<T> Success(T value)
		{
			var result = Success();
			result.Value = value;
			return result;
		}
	}
}
