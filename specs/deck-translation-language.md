# Deck translation language and native language

**Status:** implemented; fields checked in a live Desktop, saving through a deployed API not checked. **Updated:** 2026-12-31.

## Goal and scope

The application settings hold a native language, and every deck holds its own translation language. A new deck takes it from the native language at first, and it can be changed. The native language is a setting of this device, like the existing language of new decks; synchronizing settings between devices is out of scope. A deck's translation language is stored with the deck on the server and in the local database. Old decks are not assigned a language automatically. Translation suggestions use the language of the chosen deck.

## Criteria

- The native language can be picked from the list with the mouse, typed and cleared in the global settings; the value survives loss of focus and a restart. The same actions work for the language of new decks and the languages in the deck editor.
- A deck being created gets the native language by default; changing the native language does not change existing decks. The translation language can be changed on creation and editing.
- The translation language is saved and returned in both server and local mode. A change by an old client does not erase it; in PUT a missing or null field keeps the value and an empty string clears it; existing records and progress are kept.
- Suggestions use the chosen translation language; without one the user may pick a language by hand. Errors and missing suggestions do not prevent adding a card.
- The lists offer popular modern world languages, including en-US, en-GB and es-ES; historical and artificial languages are not offered. Old stored codes do not change and are shown when editing.
- The user picks a language known to the system; the server limits the code length; the new SQL Server and SQLite migration, schemas, contracts and OpenAPI agree.

## Plan

Add an optional code to the deck model and schema, migrations and all mappings; keep the field on an old PUT. Add the device setting and Desktop editors, update suggestions. Check local and server scenarios, an old client, UI and migrations. Do not apply the migration to the user's database or deploy without a separate request.

## Check

- API and Desktop built. OpenAPI exported, SDK generated.
- 54 local tests passed; the shared scenario of creating, changing, clearing and keeping on an old PUT was also checked through a real HTTP API and SQL Server in a test container. Three SQL Server migration tests passed, including repeated application and keeping old data. The user's database was not changed.
- 437 unit tests passed. Before the last UI correction 53 Desktop tests of the affected screens passed; after it 10 suggestion tests, 4 settings tests and a headless check of choosing the native language passed.
- After the mouse selection fix, 6 checks of the list and selection in all four fields, 2 settings checks and 35 deck and suggestion tests passed in Desktop.
- 2026-12-31: on the local API the fields were checked in Swagger and the column in SQL Server; a separate current Desktop build showed both fields in a live window. Saving a change through the deployed API was not checked.
