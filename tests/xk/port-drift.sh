#!/usr/bin/env bash
# Lists upstream commits that touched a file in docs/xk/PORTING-MAP.md since the row's "Based on" commit.
# Each listed commit needs a row update (ported, skipped with a reason, or stale). Exit codes:
#   0  no row is stale
#   1  at least one row is marked stale, so the milestone exit is blocked
#   2  the upstream ref or a "Based on" commit is missing (fetch upstream first), or a file a row names cannot be found
# Usage: tests/xk/port-drift.sh [--files]   (UPSTREAM_REF defaults to upstream/master; --files prints the files each
#        row resolves to, to check the map's names)
#
# Every file a row's "Upstream file" cell names is checked, not only the first. A name in backticks is a file when it
# starts with src/ or externals/ (a file, folder or glob), or when it ends in a source file extension or has a *. A
# relative name is looked up in the folder of the name before it, then in that folder's parents, then anywhere under
# src/ if exactly one file there has the name; all lookups use the tree of the row's "Based on" commit, so a file that
# upstream deleted later is still found. A path inside a submodule (externals/) stands for the submodule, whose commit is
# all this repository holds of it, and so do the relative names after it. Names in backticks that are not files (members such as `GitModule.Blame`)
# are ignored. A form's designer file (X.Designer.cs beside X.cs) holds its texts and layout, so it is checked with the
# form's own. Runs on bash 3.2 (macOS).
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
MAP="$REPO/docs/xk/PORTING-MAP.md"
UPSTREAM_REF="${UPSTREAM_REF:-upstream/master}"
SHOW_FILES=0
if [[ "${1:-}" == --files ]]; then
    SHOW_FILES=1
fi

FILE_EXTENSIONS='\.(cs|css|resx|xml|json|xlf|txt|props|targets)$'

if ! git -C "$REPO" rev-parse --verify --quiet "$UPSTREAM_REF^{commit}" > /dev/null; then
    echo "port-drift: upstream ref '$UPSTREAM_REF' not found; fetch the upstream remote first" >&2
    exit 2
fi

TREES="$(mktemp -d)"
trap 'rm -rf "$TREES"' EXIT

# Strips surrounding spaces and backticks from one table cell.
clean() {
    local value="$1"
    value="${value#"${value%%[![:space:]]*}"}"
    value="${value%"${value##*[![:space:]]}"}"
    value="${value//\`/}"
    printf '%s' "$value"
}

# Prints the file holding the list of paths in the given commit, listing it on first use.
tree_of() {
    local list="$TREES/$1"
    if [[ ! -f "$list" ]]; then
        git -C "$REPO" ls-tree -r --name-only "$1" > "$list"
    fi

    printf '%s' "$list"
}

# Turns a path that may hold * into an extended regular expression for one whole path.
to_regex() {
    printf '%s' "$1" | sed -e 's/[].[^$+?(){}|\\]/\\&/g' -e 's/\*/[^\/]*/g'
}

# Prints the path a name in a row stands for, or nothing when it cannot be found.
# Arguments: the name, the folder of the previous name, the list of paths in the row's base commit.
resolve() {
    local name="$1" folder="$2" list="$3" regex matches

    if [[ "$name" == src/* || "$name" == externals/* ]]; then
        name="${name%/}"
        regex="$(to_regex "$name")"
        if grep -Eq "^$regex(/|$)" "$list"; then
            printf '%s' "$name"
        fi

        return 0
    fi

    regex="$(to_regex "$name")"
    while [[ "$folder" == */* ]]; do
        if grep -Eq "^$(to_regex "$folder")/$regex$" "$list"; then
            printf '%s' "$folder/$name"
            return 0
        fi

        folder="${folder%/*}"
    done

    if [[ "$name" != *\** ]]; then
        matches="$(grep -E "^src/(.*/)?$regex$" "$list" || true)"
        if [[ -n "$matches" && "$matches" != *$'\n'* ]]; then
            printf '%s' "$matches"
        fi
    fi
}

# Prints the submodule a path under externals/ is in, or nothing. A submodule is one entry in the tree, without its files.
submodule_of() {
    local path="${1%/}" list="$2"
    while [[ "$path" == externals/*/* ]]; do
        path="${path%/*}"
        if grep -Fqx "$path" "$list"; then
            printf '%s' "$path"
            return 0
        fi
    done
}

rows=0
files=0
drifted=0
stale=0
unresolved=0

while IFS='|' read -r map_line upstream_cell _new_cell based_cell status_cell _; do
    map_line="${map_line%%:*}"
    based="$(clean "$based_cell")"
    status="$(clean "$status_cell")"
    rows=$((rows + 1))

    if ! git -C "$REPO" cat-file -e "$based^{commit}" 2> /dev/null; then
        echo "port-drift: 'Based on' commit '$based' for $(clean "$upstream_cell") is not in this clone" >&2
        exit 2
    fi

    list="$(tree_of "$based")"
    paths=()
    folder=""
    submodule=""
    while IFS= read -r name; do
        name="${name//\`/}"
        if [[ "$name" != src/* && "$name" != externals/* && "$name" != *\** && ! "$name" =~ $FILE_EXTENSIONS ]]; then
            continue
        fi

        path="$(resolve "$name" "$folder" "$list")"
        if [[ -n "$path" ]]; then
            submodule=""
        elif [[ "$name" == externals/* ]]; then
            submodule="$(submodule_of "$name" "$list")"
            path="$submodule"
        elif [[ -n "$submodule" ]]; then
            continue
        fi

        if [[ -z "$path" ]]; then
            echo "port-drift: '$name' in the row of $(clean "$upstream_cell") is not a file at $based" >&2
            unresolved=$((unresolved + 1))
            continue
        fi

        paths+=("$path")
        designer="${path%.cs}.Designer.cs"
        if [[ "$path" == *.cs && "$path" != *.Designer.cs ]] && grep -Fqx "$designer" "$list"; then
            paths+=("$designer")
        fi

        if grep -Fqx "$path" "$list"; then
            folder="${path%/*}"
        else
            folder="$path"
        fi
    done < <(printf '%s' "$upstream_cell" | grep -o '`[^`]*`' || true)

    if [[ ${#paths[@]} -eq 0 ]]; then
        echo "port-drift: the row of $(clean "$upstream_cell") names no upstream file" >&2
        unresolved=$((unresolved + 1))
        continue
    fi

    files=$((files + ${#paths[@]}))
    if [[ "$SHOW_FILES" -eq 1 ]]; then
        printf 'files: %s\n' "${paths[@]}"
    fi

    commits="$(git -C "$REPO" log --format='  %h %s' "$based..$UPSTREAM_REF" -- "${paths[@]}")"
    if [[ -n "$commits" ]]; then
        drifted=$((drifted + 1))
        echo "${paths[0]}$([[ ${#paths[@]} -gt 1 ]] && printf ' (+%d files)' $((${#paths[@]} - 1))) (map line $map_line, status: $status, based on $based):"
        echo "$commits"
    fi

    if [[ "$status" == stale* ]]; then
        stale=$((stale + 1))
        echo "STALE: ${paths[0]}"
    fi
done < <(grep -n -E '^\| `' "$MAP")

echo "port-drift: $rows rows, $files files, $drifted rows with upstream changes since their base, $stale stale, $unresolved names not found (upstream $UPSTREAM_REF)"

if [[ "$unresolved" -gt 0 ]]; then
    exit 2
fi

if [[ "$stale" -gt 0 ]]; then
    exit 1
fi
