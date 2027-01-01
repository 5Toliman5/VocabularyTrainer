---
name: research-pipeline
description: Investigate a VocabularyTrainer flow and produce an interactive offline HTML walkthrough with code references and data-store access. Use when the user requests a pipeline page, step-by-step flow visualization, or a map of database reads and writes.
---

# Research pipeline

Research the requested flow and produce a self-contained HTML page from structured JSON. This is a personal project: use a descriptive subject and folder name, without issue trackers or ticket identifiers. Keep the scope aligned with the user's question. Use Russian by default unless the user requests another language.

## Project context

Read `AGENTS.md` and the relevant references it links. Trace only the layers involved: WinForms → Client.Local; Desktop → Ui → Presentation → ApiClient → Api.Contract / Client.Core; API → Application → Domain and DataAccess / Infrastructure. SQL Server schema is in `src/server/VocabularyTrainer.Database`; check migrations when relevant. Treat repository code as the source for actual behavior and identify any unverified assumptions. Never expose secrets, token values, personal data or connection strings.

## Workflow

Let `S` be this skill's directory and `OUT` the output directory requested by the user. If none is specified, use `artifacts/research/<descriptive-slug>/` in the workspace. Do not overwrite existing output without checking it first.

1. Research the relevant code and, when needed, configuration and schema. Record what you did not inspect or verify.
2. Create `OUT/pipeline.json` using `node "S/scripts/pipeline.mjs" skeleton` as a starting point. Read `S/contract/pipeline.schema.json` for the required shape. Write UTF-8 JSON.
3. Use short steps grouped into phases. Identify execution layers and data stores separately; for each data access record the store, tables and read/write/update/delete/call operation. Include code paths, symbols and lines when supported by the evidence. Include issues and alternatives only when relevant, and include caveats and sources. Do not invent behavior or database access.
4. Run `node "S/scripts/pipeline.mjs" build "OUT/pipeline.json"`. The command validates first and produces `pipeline.html` beside the JSON. Fix validation errors and review meaningful warnings. Do not edit the generated HTML; change the JSON and rebuild.
5. When practical, open the generated page and check its interactive controls. Report the output files and what was not verified. Do not deploy or publish unless requested.

For English, run `node "S/scripts/pipeline.mjs" extract "OUT/pipeline.json" --out "OUT/ru.json"`, translate the values into `OUT/en.json` preserving the keys and markup, then build with `--en "OUT/en.json"`. Partial translations fall back to Russian. For other requested languages, use the JSON text directly; the optional language switch supports Russian and English.

The contract supports expandable blocks, store/table filters, comparisons, issues with options, and caveats. Use only fields defined by the schema. `pipeline.json` is the source of truth; `template/pipeline.html` and the Node script are reusable skill resources, not per-report output.
