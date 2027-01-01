namespace VocabularyTrainer.Infrastructure.Pronunciation
{
	public sealed class LocalSpeechOptions
	{
		public string? WorkerPath { get; set; }
		public SpeechEngineOptions Kokoro { get; set; } = new();
		public SpeechEngineOptions SileroRussian { get; set; } = new();
		public SpeechEngineOptions SileroGerman { get; set; } = new();
		public string? EnglishUsVoice { get; set; }
		public string? EnglishGbVoice { get; set; }
		public string? SpanishVoice { get; set; }
		public string? RussianVoice { get; set; }
		public string? GermanVoice { get; set; }
	}

	public sealed class SpeechEngineOptions
	{
		public string? PythonPath { get; set; }
		public string? LibraryDirectory { get; set; }
		public string? ModelPath { get; set; }
		public string? VoicesPath { get; set; }
		public string? ModelVersion { get; set; }
	}
}
