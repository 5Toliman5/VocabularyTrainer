using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Common.Wrappers;
using Microsoft.Extensions.Options;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Infrastructure.Pronunciation
{
	public sealed class LocalSpeechProvider(IOptions<LocalSpeechOptions> options) : IPronunciationProvider
	{
		private const int MaxAudioBytes = 2_000_000;
		private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
		private readonly SemaphoreSlim _gate = new(2);

		public async Task<Result<byte[]>> SynthesizeAsync(int userId, string text, string locale, string voice, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			var config = options.Value;
			var engine = locale switch
			{
				"ru-RU" => config.SileroRussian,
				"de-DE" => config.SileroGerman,
				"en-US" or "en-GB" or "es-ES" => config.Kokoro,
				_ => null,
			};
			var chosenVoice = locale switch
			{
				"en-US" => config.EnglishUsVoice ?? voice,
				"en-GB" => config.EnglishGbVoice ?? voice,
				"es-ES" => config.SpanishVoice ?? voice,
				"ru-RU" => config.RussianVoice ?? voice,
				"de-DE" => config.GermanVoice ?? voice,
				_ => voice,
			};
			var isKokoro = locale is "en-US" or "en-GB" or "es-ES";
			var worker = config.WorkerPath ?? Path.Combine(AppContext.BaseDirectory, "Pronunciation", "synthesis_worker.py");

			if (engine is null || string.IsNullOrWhiteSpace(engine.ModelVersion) || !File.Exists(engine.PythonPath) ||
				!Directory.Exists(engine.LibraryDirectory) || !File.Exists(engine.ModelPath) || !File.Exists(worker) ||
				(isKokoro && !File.Exists(engine.VoicesPath)))
			{
				return Failure("pronunciation.unavailable");
			}

			var keyBytes = JsonSerializer.SerializeToUtf8Bytes(new object[] { userId, text, locale, chosenVoice, engine.ModelVersion });
			var key = Convert.ToHexString(SHA256.HashData(keyBytes));
			if (TryGetCached(key, out var cached)) return Result<byte[]>.Success(cached);

			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(TimeSpan.FromSeconds(30));
			var entered = false;

			try
			{
				await _gate.WaitAsync(timeout.Token);
				entered = true;
				if (TryGetCached(key, out cached)) return Result<byte[]>.Success(cached);

				var request = JsonSerializer.Serialize(new
				{
					engine = isKokoro
						? "kokoro"
						: "silero",
					library_directory = engine.LibraryDirectory,
					model_path = engine.ModelPath,
					voices_path = engine.VoicesPath,
					language = locale.ToLowerInvariant() switch { "es-es" => "es", var other => other },
					text,
					voice = chosenVoice,
				});
				var result = await RunAsync(engine.PythonPath!, worker, request, timeout.Token);

				if (result.Successful)
				{
					if (_cache.Count >= 128) _cache.Clear();
					_cache[key] = new CacheEntry(result.Value, DateTimeOffset.UtcNow.AddHours(1));
				}

				return result;
			}
			catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
			{
				return Failure("pronunciation.timeout");
			}
			finally
			{
				if (entered) _gate.Release();
			}
		}

		private static async Task<Result<byte[]>> RunAsync(string python, string worker, string request, CancellationToken cancellationToken)
		{
			var start = new ProcessStartInfo(python)
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardInput = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardInputEncoding = new UTF8Encoding(false),
			};
			start.Environment["PYTHONUTF8"] = "1";
			start.ArgumentList.Add(worker);
			using var process = new Process { StartInfo = start };

			try
			{
				if (!process.Start()) return Failure("pronunciation.unavailable");
			}
			catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
			{
				return Failure("pronunciation.unavailable");
			}

			try
			{
				var errors = process.StandardError.ReadToEndAsync(cancellationToken);
				await process.StandardInput.WriteAsync(request.AsMemory(), cancellationToken);
				process.StandardInput.Close();
				using var buffer = new MemoryStream();
				var chunk = new byte[8192];
				int count;

				while ((count = await process.StandardOutput.BaseStream.ReadAsync(chunk, cancellationToken)) > 0)
				{
					if (buffer.Length + count > MaxAudioBytes) return Failure("pronunciation.provider_error");
					buffer.Write(chunk, 0, count);
				}

				await process.WaitForExitAsync(cancellationToken);
				await errors;
				var bytes = buffer.ToArray();

				if (process.ExitCode == 2) return Failure("pronunciation.unavailable");

				if (process.ExitCode != 0 || bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
				{
					return Failure("pronunciation.provider_error");
				}

				return Result<byte[]>.Success(bytes);
			}
			catch (IOException)
			{
				return Failure("pronunciation.provider_error");
			}
			finally
			{
				if (!process.HasExited) process.Kill(entireProcessTree: true);
			}
		}

		private bool TryGetCached(string key, out byte[] value)
		{
			if (_cache.TryGetValue(key, out var entry) && entry.ExpiresAt > DateTimeOffset.UtcNow)
			{
				value = entry.Audio;
				return true;
			}

			_cache.TryRemove(key, out _);
			value = [];
			return false;
		}

		private sealed record CacheEntry(byte[] Audio, DateTimeOffset ExpiresAt);

		private static Result<byte[]> Failure(string code)
		{
			return Result<byte[]>.Failure("Pronunciation is unavailable.", ResultErrorKind.Unknown, code);
		}
	}
}
