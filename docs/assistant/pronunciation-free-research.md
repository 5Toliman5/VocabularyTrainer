# Free pronunciation: research

Checked on 2026-12-26. At the time of the research no source was connected; no subscriptions or payment details were set up. The later choice and the current implementation are described in the [reference](pronunciation.md).

## Options

- **Google Cloud Text-to-Speech:** the [pricing page](https://cloud.google.com/text-to-speech/pricing) lists 4 million free characters a month for Standard and WaveNet and 1 million for Neural2 and Chirp 3 HD; after that payment is charged automatically. The [overview page](https://cloud.google.com/text-to-speech) lists 1 million for WaveNet; the pages disagree, so check the limit before setup. Billing must be enabled. SSML characters count too. REST and many languages and voices are supported; the needed languages and regions need a separate check. Terms of storing audio and the applicable agreement are not checked yet.
- **Azure Speech F0:** the [official pricing](https://azure.microsoft.com/en-us/pricing/details/speech/) lists 0.5 million free characters of neural TTS a month. But the [terms for output audio](https://www.microsoft.com/licensing/terms/product/MicrosoftAzure/all) grant the right to use output of prebuilt neural voices to paid-tier customers. Using and caching F0 in the product cannot be considered allowed without checking the applicable agreement; the user has not allowed a paid tier yet.
- **Local Piper:** the [engine](https://github.com/OHF-Voice/piper1-gpl) runs locally with no per-request fee but needs computing resources and installed voices. The current engine is GPL-3.0-or-later; [voice licensing](https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/LICENSING.md) depends on the model and the whole data chain. Commercial use of some voices is restricted. The old repository is archived, and its MIT licence does not settle the licences of dependencies and voices. Quality, speed and coverage are not checked.
- **System voices:** [Windows SpeechSynthesizer](https://learn.microsoft.com/en-us/uwp/api/windows.media.speechsynthesis.speechsynthesizer?view=winrt-28000) uses installed voices; available languages depend on the machine. It depends on the OS and hosting, but has no cloud API fee per request.

## Subscriptions

[OpenAI](https://help.openai.com/en/articles/9039756-managing-billing-for-chatgpt-and-the-api-platform) separates the ChatGPT subscription from API billing. Possible promotional credits depend on the terms of a particular subscription and organization; their presence is not established. That some applications take part in using a subscription does not mean there is a TTS API for an arbitrary server.

[Anthropic](https://support.claude.com/en/articles/9876003-why-is-claude-api-usage-billed-separately-from-my-paid-claude-plan) also separates subscription and API; Max, Ultra and Team include monthly API credits under the provider's terms. [Claude voice mode](https://support.claude.com/en/articles/11101966-use-voice-mode) is documented as a conversation in the app, not a TTS endpoint for an arbitrary application. A suitable synthesis API and the applicability of credits to it are not confirmed.

## Conclusion for implementation

For a zero price per request without cloud billing, a local engine and the rights to specific voices are worth researching; hosting and maintenance costs remain. For a quick cloud prototype Google offers a free limit but needs billing and protection against overrun, and cache terms are not confirmed yet. Azure F0 requires clarifying audio usage rights before a choice. Do not declare the deployment free or the pronunciation quality checked.
