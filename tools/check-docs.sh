#!/usr/bin/env bash
# Fails when a pull request changes the product but no documentation.
# Usage: PR_BODY="..." tools/check-docs.sh <base> <head>
set -euo pipefail

changed=$(git diff --name-only "$1...$2")

code=$(grep -vE '^(tests|docs|specs)/' <<<"$changed" | grep -E '\.(cs|sql|resx|csproj|sqlproj|props|ps1|sh|yml)$' || true)
docs=$(grep -E '^(docs/|specs/|AGENTS\.md$|tools/README\.md$)' <<<"$changed" || true)

if [[ -z "$code" || -n "$docs" ]]; then
	echo "Documentation check passed."
	exit 0
fi

# A reason is required, so that skipping is a visible choice.
if grep -qE '^Docs: not needed[ ,:(—-]+[^[:space:]]' <<<"${PR_BODY:-}"; then
	echo "Documentation skipped by the pull request description."
	exit 0
fi

echo "These files changed without any change in docs/, specs/ or AGENTS.md:"
echo "$code"
echo
echo "Update the documentation (see AGENTS.md), or add a line to the pull request description:"
echo "Docs: not needed - <reason>"
exit 1
