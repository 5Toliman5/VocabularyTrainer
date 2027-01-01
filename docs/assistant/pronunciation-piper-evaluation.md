# Piper: evaluating a pronunciation candidate

Checked on 2026-12-26 in a separate temporary folder, without changing the system installation and without a paid API. The project has no approved full list of needed languages; en-US, en-GB, de-DE, fr-FR and ru-RU from the draft specification were taken for a preliminary comparison. This is no decision about final coverage.

## Conditions and results

Windows x64, Python 3.12.10, piper-tts 1.9.2, onnxruntime 1.32.0, CPU; medium models downloaded from the official catalog through `piper.download_voices`. Loading a model into the process took 0.665–0.762 s; the following synthesis of one word or a short phrase took 0.052–0.243 s. These are separate local measurements on the current machine, without HTTP, parallel load or a cold process start; no SLA is established.

| Language and voice | Model load, s | Word: generation / audio length, s | Phrase: generation / audio length, s | Data by the model card and base |
| --- | ---: | ---: | ---: | --- |
| en-US joe | 0.710 | 0.224 / 0.836 | 0.097 / 1.846 | CC0 / rdh CC0 |
| en-GB northern_english_male | 0.762 | 0.052 / 0.824 | 0.084 / 1.637 | CC BY-SA 4.0 / rdh CC0 |
| de-DE thorsten | 0.668 | 0.060 / 1.057 | 0.086 / 1.649 | CC0 / rdh CC0 |
| fr-FR gilles | 0.665 | 0.243 / 5.561 | 0.093 / 1.985 | CC0 / rdh CC0 |
| ru-RU denis | 0.714 | 0.080 / 1.277 | 0.105 / 1.881 | CC0 / rdh CC0 |

The texts are simple control words and phrases, not user data. Five repeated runs of `bonjour` on gilles gave 4.017–4.911 s of audio. The length is anomalous; one number cannot show the cause. The alternative fr-FR siwis: five runs of `bonjour` gave 0.859–0.882 s of audio and 0.043–0.202 s of generation after loading the model; its data and the hifi_tts_92 base are listed as CC BY 4.0. Synthesis time does not include model loading.

**Quality by ear is not confirmed:** the current assistant environment does not accept audio as input. WAV files are saved for a human to listen to; their existence and length do not prove correct pronunciation, stress, intelligibility, phrase quality or homograph resolution. Piper cannot be finally accepted as suitable yet. In particular gilles needs a check by ear, not inclusion by default. In practice separate trials of homographs, stress, numbers and language variants by native speakers are needed.

## Licences and reproducibility

The [Piper project list](https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/COMMERCIAL_USE.md) names these variants among training data chains that allow commercial use, but the project itself does not license the models and notes the uncertainty of the legal assessment. The [project licensing rules](https://github.com/OHF-Voice/piper1-gpl/blob/main/docs/LICENSING.md) require checking the model card and the whole training chain; old models with the same name could derive from lessac. The current engine is GPL-3.0-or-later; check the obligations and all dependencies before distribution and integration. CC BY and CC BY-SA have further conditions whose applicability should be checked for the particular way of use and delivery. The cards were downloaded separately on the day of the experiment; that they match the byte-exact release still needs confirmation before delivery.

SHA-256 of the models: joe `abf4b998e34045cbd00eaf050de2de620f81ded6eb8b85a24b022a1c2b3f08d2`; northern `41199d55776c142c151e018cf77bea80ca5f01b7b834f81cd781df5b751bf2fb`; thorsten `fd270eb3d1ebf91d763f8a0f949b1b1bebdfefaea18c3aaf8577dd34536e064f`; gilles `a1708d16f17f16739921c50bec68178483f5e345d2b98109e3e7043843825cd5`; denis `879bc365cb14d1380e3f5ed6044162ccf54c99f6161871569b7f830aec3ce841`; siwis `b1d946fd68d0347155fa59bce0a018924abbeF3c1561181db45ca463d83963ef` (the case of hexadecimal digits does not matter).

The models and WAV files are outside the git worktree in the neighbouring `piper-eval` folder; they are not added to the repository. This research describes the state at the time of the experiment; the current implementation and choice of engines are in the [reference](pronunciation.md).

## Owner's feedback

After listening to the samples the owner confirmed that the voices are suitable and chose `fr_FR-siwis-medium` for French. This is acceptance of these samples, not a check of all pronunciations, stresses or homographs. Tempo and variation settings have not been changed yet.
