#!/usr/bin/env bash
# Builds the sketches and renders each to PNG with headless Edge.
set -e
cd "$(dirname "$0")"
node build.js
browser="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
here=$(cygpath -m "$PWD")
profile=$(cygpath -m "$(mktemp -d)")
for page in *.html; do
	name=${page%.html}
	"$browser" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 --window-size=1440,900 --user-data-dir="$profile" --screenshot="$here/$name.png" "file:///$here/$page" >/dev/null 2>&1
	rm "$page"
done
