using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace VocabularyTrainer.Domain.Models.Pronunciation
{
	public sealed record PronunciationIdentity(byte[] CacheKey, byte[] IdentityBytes)
	{
		private static readonly UTF8Encoding Utf8 = new(false, true);

		public static PronunciationIdentity Create(string text, string locale, string engine, string voice, string modelVersion, string outputProfile)
		{
			ArgumentNullException.ThrowIfNull(text);
			ArgumentNullException.ThrowIfNull(locale);
			ArgumentNullException.ThrowIfNull(engine);
			ArgumentNullException.ThrowIfNull(voice);
			ArgumentNullException.ThrowIfNull(modelVersion);
			ArgumentNullException.ThrowIfNull(outputProfile);

			using var stream = new MemoryStream();
			var components = new[] { "pronunciation-v1", text, locale, engine, voice, modelVersion, outputProfile };
			var length = new byte[4];

			foreach (var component in components)
			{
				var bytes = Utf8.GetBytes(component);
				BinaryPrimitives.WriteUInt32BigEndian(length, checked((uint)bytes.Length));
				stream.Write(length);
				stream.Write(bytes);
			}

			var identity = stream.ToArray();
			if (identity.Length > 4096) throw new ArgumentOutOfRangeException(nameof(text), "Pronunciation identity exceeds storage limit.");

			return new PronunciationIdentity(SHA256.HashData(identity), identity);
		}
	}
}
