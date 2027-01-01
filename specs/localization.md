# Languages: ru, en-US, de, es

**Status:** implemented, some checks not done

**Updated:** 2026-12-27

## Problem and goal

All client and server texts were English only. The user must see the interface, error messages and code e-mails in Russian, English (en-US) or German.

## Scope and decisions

- In scope: all WinForms texts (including tooltips, dialogs and accessible names), ApiClient messages, expected API errors and the code e-mail.
- Out of scope: user data (words, deck names), logs, Swagger, technical configuration exceptions, buttons of Windows system dialogs.
- The default language is taken from Windows (ru/de), otherwise en-US. The choice on the Appearance tab is stored on the device and applies after a restart.
- `.resx` resources; the neutral language is en-US. Error codes and the wire contract do not change.

## Scenarios and acceptance criteria

- [ ] In each of the three languages the sign-in screens and the five tabs show translated texts without cut captions.
- [ ] The chosen language is saved and in effect after a restart.
- [x] Card counts use correct plural forms (the Russian forms for 1, 2 and 5 cards).
- [x] The API answers errors in the language of `Accept-Language`; without the header or with an unknown language, in English.

## Avalonia client and Spanish

The language is chosen on the Appearance page, as in WinForms, but applies at once, without a restart. Spanish (es-ES) was added to the Avalonia client and to Application and ApiClient messages; WinForms is frozen and keeps three languages. Spanish texts are translated from English and not checked by a native speaker.

- [x] A language chosen in the list applies at once and stays after the handler (`LanguageTests`, headless).
- [x] All client and server languages have the same keys and placeholders (`LanguageTests`, `ResourceTests`).
- [x] The API answers in Spanish to `es-ES` (`Errors_AreLocalizedByAcceptLanguage`).
- [x] Text cut on any of the five pages in a 1024×660 window is shown in full on hover, in all four languages (`EveryCutText_OnEveryPage_CanBeReadOnHover`, headless).
- [ ] Spanish in a window: five pages were reviewed on 1024×660 snapshots; sign-in, dialogs, tooltips and help were not, and the translations were proofread without native speakers.

## Implementation plan

- WinForms: `Shared/Constants.cs` reads `Resources/Strings*.resx`; `Preferences/LanguagePreference.cs`; the choice is in `AppearancePage`.
- Application, ApiClient: their own `Resources/Messages*.resx`.
- Api: request localization by `Accept-Language` only (only the UI culture changes).
- ApiClient: sends `Accept-Language` from `CurrentUICulture`.
- API and compatibility: the contract does not change; old clients get English.
- Data, migrations: not affected.

## Verification of the result

| Criterion | Check | Result |
| --- | --- | --- |
| Texts and layout | Screenshots from a harness with test data, 1100×760 window | ru and de reviewed: sign-in, five tabs, the new deck, word editing and help dialogs; tabs reviewed again after fixing cut text. en not reviewed separately; lists with data, tooltips and confirmation windows not checked |
| Saving the choice | Manual check | Not done: the user has to start the application |
| Plural forms | Calling `Constants.CardCountText` for 0, 1, 2, 5, 11, 21, 22, 112 | Passed for en and de; ru checked on a screenshot (2 cards), the harness console did not print Cyrillic |
| API response language | A harness with the same middleware: no header, ru-RU, de-DE, en-US, fr-FR | Passed; the full path client → API with a database and the code e-mail were not checked |
