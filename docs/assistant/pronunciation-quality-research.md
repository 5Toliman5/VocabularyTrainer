# Research of Piper quality and free alternatives

Date: 2026-12-26. The comparison was run locally on Windows x64, CPU, without paid APIs; WAV samples were given to the user. The assistant cannot listen to them in this environment, so quality and pronunciation by ear are not confirmed.

## Piper

Piper 1.9.2, voices en-US joe, en-GB northern_english_male, de-DE thorsten, fr-FR siwis, ru-RU denis. Each got the same "word + short phrase" pair for its language. For all five the actual parameters of the voice files: `length_scale=1`, `noise_scale=0.5`, `noise_w=0.333`. Versions `length_scale=1.15`, `noise_scale=0.3/noise_w=0.3` and `noise_scale=0.8/noise_w=0.8` were also produced. Two variability parameters changed at once and random values were not fixed; this is an exploratory, not a controlled blind comparison. For en-US `en_US-ljspeech-high` was also produced, but it is another speaker and model, so the comparison does not isolate the effect of the medium/high level. Parameters, values and PCM files are saved in a local experiment folder outside the repository.

Synthesis of one short sample with an already loaded model took about 0.13–0.31 s, and ljspeech-high 0.73 s; no load was simulated. Speed does not prove quality. According to the [Piper API](https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/API_PYTHON.md), length_scale changes tempo, noise_scale sound variability, noise_w_scale phoneme duration. They do not guarantee correct stress or homographs. Server parameters were not changed after the experiment.

## Local alternatives

- [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M), Apache 2.0, through [kokoro-onnx](https://github.com/thewh1teagle/kokoro-onnx), MIT, was tried locally on the same phrases: en-US af_heart, en-GB bf_emma and fr-FR ff_siwis. Model load 1.74 s; generation of each phrase 1.22–1.31 s for 1.98–2.53 s of audio. Single measurements, not a load test or quality comparison. The [voice list](https://huggingface.co/hexgrad/Kokoro-82M/blob/main/VOICES.md) names no German or Russian and warns that short fragments and non-English languages may work worse; weights and dependencies may carry separate licence notices.
- [MeloTTS](https://github.com/myshell-ai/MeloTTS) is an MIT library; its main list has English and French but no German or Russian. The project claims real time on CPU; not checked locally. Check model and dependency licences before use.
- [XTTS-v2](https://github.com/coqui-ai/TTS/blob/dev/docs/source/models/xtts.md) supports English, French, German and Russian, but the [model licence](https://huggingface.co/coqui/XTTS-v2/blob/main/LICENSE.txt) restricts the model and its output to non-commercial use. Not checked locally.

Result: technically Kokoro suits a further comparison of English and French with Piper but does not cover the whole preliminary language matrix. It cannot be claimed that any model sounds better or more exact before listening and checking stress. A meaningful choice needs the same short cards, homographs, different accents, repeated syntheses and blind listening at equal loudness; hosting and resources are not free in an absolute sense.

## Spanish: an additional sample

For one and the same text local recordings `es_ES-davefx-medium` (Piper 1.9.2, standard and three settings) and `ef_dora`/`em_alex` (Kokoro ONNX 0.7.0) were also made. The assistant did not listen to the audio; quality and accent of the Kokoro voices are not confirmed. Piper is the Spain variant; the [model card](https://huggingface.co/rhasspy/piper-voices/blob/main/es/es_ES/davefx/medium/MODEL_CARD) states CC0 for the davefx data and the rdh base, but rights and dependencies must be checked separately. The conditions of this run do not allow comparing speed measurements with the previous one. This experiment by itself added no support; the current state is in the [reference](pronunciation.md).

## Russian and German: research of alternatives after the owner's decision

The base matrix is now ru, en-US, en-GB, de and es-ES; for languages Kokoro supports the owner chose Kokoro. The current implementation is described in the [reference](pronunciation.md). French is excluded from the base list.

For comparison, Russian Silero voices `v5_6_ru` (xenia, baya, aidar, eugene) and German `v3_de` (eva_k, karlsson, friedrich) were synthesized locally on CPU. The authors claim automatic stress and homograph handling for `v5_6_ru`, but the [main Silero licence](https://github.com/snakers4/silero-models/blob/master/LICENSE) restricts commercial use. Russian `v5_cis_base` ru_oksana and ru_igor were also synthesized, which the authors put under [MIT](https://github.com/snakers4/silero-models/blob/master/LICENSE_CIS); that model has no automatic stress, and stress was set by hand for the samples. Source: [Silero description](https://github.com/snakers4/silero-models). Check delivery terms, dependencies and quality of individual voices.

Samples of Piper de_DE-kerstin-medium and ru_RU-natasha-medium were also obtained locally; [both models](https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/COMMERCIAL_USE.md) use a data chain that includes CC BY 4.0, but the owner had already judged the previous Russian Piper unsatisfactory. The assistant cannot listen to audio; there is no quality comparison yet. Experimental WAV files and metrics are saved outside git next to earlier samples and are not included in the product.

[Chatterbox Multilingual](https://huggingface.co/ResembleAI/chatterbox) is a separate local alternative with claimed German and Russian and an MIT licence. It has about 0.5 billion parameters and the [project is archived](https://github.com/resemble-ai/chatterbox); at the time of the search quality, requirements and speed on this computer had not been checked; results of a local trial are below. Before including it, assess dependencies, the particular voice and the origin of the weights. After listening the owner chose Silero for ru/de; the rights to production use must be settled before release.

## Chatterbox Multilingual v2: a local trial

Intel Core i7-8700K, Windows, CPU, 4 threads, Python 3.12, `chatterbox-tts` 0.1.7, built-in voice, Russian and German with the same phrases as in the previous comparison. Loading weights took 34.36 s without importing Python; the first Russian generation 259.93 s for 3.20 s of sound, the following German 44.90 s for 4.20 s. These are single measurements, the first includes initial preparation; comparing different languages and earlier runs is no controlled benchmark. Both WAV files were created and are not silence, but the assistant cannot judge quality by ear. The German pass printed `forcing EOS`, so completeness of the phrase must be checked by listening.

The `russian_text_stresser` module is not installed: the source reported that it skipped stress placement. For a standalone ru/de trial the initialization of the Chinese segmenter and table was disabled at run time (they take no part in ru/de processing); the built-in Perth watermark was not disabled. Dependency compatibility needed setuptools 80.9.0. A product needs a check of a standard reproducible run and of the effect of Russian stress placement. The source weights and WAV files are saved outside git.

[Chatterbox](https://huggingface.co/ResembleAI/chatterbox) and [Perth](https://github.com/resemble-ai/Perth/blob/master/LICENSE) have MIT licences; dependency licences, the legal status of the built-in voice and weight versions are checked separately. The project is, [per the developer](https://github.com/resemble-ai/chatterbox), archived. After listening the owner chose Silero; this is not a general comparative quality study.
