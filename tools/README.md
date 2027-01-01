# API v1

Use the canonical /api/v1 routes for new clients. The original /api routes remain aliases for existing installations. Only the canonical paths appear in Swagger so SDKs expose one operation per action.

## Updating the contract

From the repository root with .NET 10, Node.js and PowerShell installed, run

```powershell
./tools/generate-sdk.ps1
```

This exports openapi-v1.json without opening a network listener, loading data or requiring database and JWT settings. It generates a fetch-based TypeScript SDK under artifacts/sdk. Commit the reviewed JSON snapshot alongside API changes. Generated sources are build artifacts. Use -SkipExport to regenerate from the checked-in snapshot or -OutputDirectory to choose another generated-source directory.

```ts
import { VocabularyTrainerClient } from './sdk';

const api = new VocabularyTrainerClient({
    BASE: 'https://your-api.example',
    TOKEN: async () => session.getAccessToken()
});
const words = await api.training.getApiV1TrainingCandidates({ scope: 'all', limit: 25 });
```

Supply your own authenticated session per user. Reuse a review UUID only for retries of the same answer. On failure inspect the ProblemDetails code in the API error body. Use the HTTP status as a fallback for unknown codes. Server detail strings can change.

## Compatibility

Keep v1 changes additive. Retain existing enum values, required fields, status codes and routes. Introduce a new version alongside v1 for incompatible operations. CI regenerates the snapshot, compares pull requests with their base branch using oasdiff and uploads the generated SDK. The first snapshot establishes the baseline. Schema comparison cannot detect behavioral changes such as a new scheduling rule.

Clients ignore response fields they do not know, so response schemas are left open and a new response field is additive. [oasdiff-levels.txt](oasdiff-levels.txt) lowers the findings that only come from comparing with an older, closed snapshot. To run the comparison locally with Docker

```powershell
git show origin/master:openapi-v1.json > artifacts/previous.json
```

```powershell
docker run --rm -v "${PWD}:/spec:ro" tufin/oasdiff:latest breaking /spec/artifacts/previous.json /spec/openapi-v1.json --fail-on ERR --severity-levels /spec/tools/oasdiff-levels.txt
```
