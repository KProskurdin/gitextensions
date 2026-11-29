#!/usr/bin/env bash
# Reports upstream test classes that changed since the fork base and are mirrored by the fork, in every shadow test
# project (each fork test directory is paired with the upstream one it compiles):
#   - the XplatLinux*.cs and XplatMac*.cs counterparts (from each file's "// Mirrors: <class>" line);
#   - the classes named in the XplatPlatformSkips.cs entries (a method entry names its class; a class entry is the class).
# A mirrored upstream file that changed since the fork base, or that no longer exists, needs its mirror reviewed.
# Exit codes:
#   0  no mirrored upstream file needs review
#   1  at least one mirrored upstream file changed or is missing
#   2  the upstream ref, the fork base, or the SYNC-LOG entry is missing
# Usage: tests/xplat/xplat-drift.sh   (UPSTREAM_REF defaults to upstream/master). Runs on bash 3.2 (macOS).
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
UPSTREAM_REF="${UPSTREAM_REF:-upstream/master}"
SYNC_LOG="$REPO/docs/xplat/SYNC-LOG.md"

# Fork test directory (relative to tests/xplat) and the upstream test directory it compiles.
PROJECTS=(
    "GitCommands.Tests|tests/app/UnitTests/GitCommands.Tests"
    "GitExtensions.Extensibility.Tests|tests/app/UnitTests/GitExtensions.Extensibility.Tests"
    "GitExtUtils.Tests|tests/app/UnitTests/GitExtUtils.Tests"
    "ResourceManager.Tests|tests/app/UnitTests/ResourceManager.Tests"
    "plugins/DeleteUnusedBranches.Tests|tests/plugins/UnitTests/DeleteUnusedBranches.Tests"
    "plugins/GitUIPluginInterfaces.Tests|tests/plugins/UnitTests/GitUIPluginInterfaces.Tests"
    "plugins/ReleaseNotesGenerator.Tests|tests/plugins/UnitTests/ReleaseNotesGenerator.Tests"
    "plugins/BuildServerIntegration/AppVeyorIntegration.Tests|tests/plugins/UnitTests/BuildServerIntegration/AppVeyorIntegration.Tests"
    "plugins/BuildServerIntegration/AzureDevOpsIntegration.Tests|tests/plugins/UnitTests/BuildServerIntegration/AzureDevOpsIntegration.Tests"
    "plugins/BuildServerIntegration/GitHubActionsIntegration.Tests|tests/plugins/UnitTests/BuildServerIntegration/GitHubActionsIntegration.Tests"
    "plugins/BuildServerIntegration/GitlabIntegration.Tests|tests/plugins/UnitTests/BuildServerIntegration/GitlabIntegration.Tests"
    "plugins/BuildServerIntegration/JenkinsIntegration.Tests|tests/plugins/UnitTests/BuildServerIntegration/JenkinsIntegration.Tests"
)

if ! git -C "$REPO" rev-parse --verify --quiet "$UPSTREAM_REF^{commit}" > /dev/null; then
    echo "xplat-drift: upstream ref '$UPSTREAM_REF' not found; fetch the upstream remote first" >&2
    exit 2
fi

BASE="$(grep -E '^\| Fork base' "$SYNC_LOG" | grep -oE '`[0-9a-f]{7,40}`' | head -n 1 | tr -d '`' || true)"
if [[ -z "$BASE" ]] || ! git -C "$REPO" cat-file -e "$BASE^{commit}" 2> /dev/null; then
    echo "xplat-drift: fork base not found in $SYNC_LOG" >&2
    exit 2
fi

# Prints the upstream test files under $2 that declare "class $1" (a partial class has several), one per line, or
# nothing. The word's end is spelled out: macOS's regular expressions have no \b.
find_upstream_file() {
    git -C "$REPO" grep -l -E "class $1([^A-Za-z0-9_]|\$)" "$UPSTREAM_REF" -- "$2" 2> /dev/null \
        | sed "s#^$UPSTREAM_REF:##" || true
}

# Lines of "<upstream test dir>|<mirrored class>", a tab, and a fork file that mirrors it; bash 3.2 has no associative
# arrays, so the pairs are collected here and grouped by key below.
MIRRORS="$(mktemp)"
trap 'rm -f "$MIRRORS"' EXIT

add_mirror() {
    printf '%s|%s\t%s\n' "$1" "$2" "$3" >> "$MIRRORS"
}

for project in "${PROJECTS[@]}"; do
    test_dir="$HERE/${project%%|*}"
    upstream_tests="${project#*|}"
    [[ -d "$test_dir" ]] || continue

    for file in "$test_dir"/XplatLinux*.cs "$test_dir"/XplatMac*.cs; do
        [[ -e "$file" ]] || continue
        source="${project%%|*}/$(basename "$file")"
        marker="$(grep -oE '^// Mirrors: .*' "$file" | head -n 1 | sed 's#^// Mirrors: ##' | tr -d '\r' || true)"
        if [[ -z "$marker" ]]; then
            echo "MARKER: $source has no '// Mirrors:' line"
            printf '%s\t%s\n' "$upstream_tests|(no marker: $source)" "$source" >> "$MIRRORS"
            continue
        fi
        if [[ "$marker" == none* ]]; then
            continue
        fi
        add_mirror "$upstream_tests" "$marker" "$source"
    done

    skips="$test_dir/XplatPlatformSkips.cs"
    [[ -f "$skips" ]] || continue
    source="${project%%|*}/XplatPlatformSkips.cs"
    # Entries are tuples whose first item is a dotted test name: ("Namespace.Class.Method", Reason).
    while IFS= read -r entry; do
        entry="${entry#(\"}"
        entry="${entry%\"}"
        last="${entry##*.}"
        # A class entry ends with the class name; a method entry ends with the method, after its class.
        if [[ -n "$(find_upstream_file "$last" "$upstream_tests")" ]]; then
            class="$last"
        else
            class="${entry%.*}"
            class="${class##*.}"
        fi
        add_mirror "$upstream_tests" "$class" "$source"
    done < <(grep -oE '\("[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+"' "$skips")
done

# Each key once, with its fork files joined by ", " in the order they were found.
grouped="$(awk -F'\t' '!seen[$0]++ { files[$1] = ($1 in files) ? files[$1] ", " $2 : $2 }
    END { for (key in files) print key "\t" files[key] }' "$MIRRORS" | sort)"

echo "xplat-drift: checking $(printf '%s' "$grouped" | grep -c . || true) mirrored classes against $UPSTREAM_REF since fork base $BASE"

needs_review=0
while IFS=$'\t' read -r key source; do
    [[ -n "$key" ]] || continue
    upstream_tests="${key%%|*}"
    name="${key#*|}"
    upstream_file="$(find_upstream_file "$name" "$upstream_tests")"

    if [[ -z "$upstream_file" ]]; then
        needs_review=$((needs_review + 1))
        echo "MISSING: $name (from $source): no upstream class in $UPSTREAM_REF:$upstream_tests"
        continue
    fi

    upstream_files=()
    while IFS= read -r file; do
        upstream_files+=("$file")
    done <<< "$upstream_file"
    commits="$(git -C "$REPO" log --format='  %h %s' "$BASE..$UPSTREAM_REF" -- "${upstream_files[@]}")"
    if [[ -n "$commits" ]]; then
        needs_review=$((needs_review + 1))
        echo "CHANGED: $name (from $source) -> $(printf '%s' "$upstream_file" | tr '\n' ' ')"
        echo "$commits"
    fi
done <<< "$grouped"

echo "xplat-drift: $needs_review mirrored classes need review (missing or changed)"

if [[ "$needs_review" -gt 0 ]]; then
    exit 1
fi
