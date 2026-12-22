# Test repositories. Everything has fixed dates, so both apps get the same commits.
function At([string] $d) { $env:GIT_AUTHOR_DATE = $env:GIT_COMMITTER_DATE = $d }
function Put([string] $path, [string] $text) { $d = Split-Path -Parent $path; if ($d) { New-Item -ItemType Directory -Force $d | Out-Null }; [IO.File]::WriteAllText((Join-Path (Get-Location) $path), $text) }
function Commit-F([string] $path, [string] $text, [string] $m, [string] $d) { Put $path $text; git add -A; At $d; git commit -q -m $m }
function Guard { if ((Get-Location).Path -notlike "$base\*") { throw "outside the scratch folder: $(Get-Location)" } }
$parser = { param($extra) "namespace Demo;`n`npublic static class Parser`n{`n$extra    public static int Parse(string text) => int.Parse(text.Trim());`n`n    public static bool IsNumber(string text)`n    {`n        return int.TryParse(text, out _);`n    }`n}`n" }

function New-Rich {
    New-Item -ItemType Directory -Force "$live\lib" | Out-Null
    Push-Location "$live\lib"; Guard
    git init -q; Commit-F 'lib.txt' "one`n" 'Library start' '2026-11-01T09:00:00'; Commit-F 'lib.txt' "one`ntwo`n" 'Library second' '2026-11-01T10:00:00'; git switch -q -c side; git switch -q master
    Pop-Location
    New-Item -ItemType Directory -Force "$live\demo" | Out-Null
    Push-Location "$live\demo"; Guard
    git init -q
    Commit-F 'README.md' "# Demo`n`nA small project.`n" 'Initial commit' '2026-11-02T10:00:00'
    Commit-F 'src/Parser.cs' (& $parser '') 'Add the parser' '2026-11-03T11:20:00'
    Put '.gitignore' "*.log`nbin/`n"; Put '.gitattributes' "*.bat eol=crlf`n"; Put '.mailmap' "Alex Example <alex@example.invalid>`n"
    Commit-F 'README.md' "# Demo`n`nA small project.`n`nRun it with dotnet run.`n" 'Explain how to run it' '2026-11-04T09:15:00'
    At '2026-11-04T10:00:00'; git tag -a v1.0 -m 'First release'
    git switch -q -c feature/login
    $env:GIT_AUTHOR_NAME = 'Sam Sample'; $env:GIT_AUTHOR_EMAIL = 'sam@example.invalid'
    Commit-F 'src/Login.cs' "namespace Demo;`n`npublic sealed class Login`n{`n    public bool Check(string user) => user.Length > 0;`n}`n" 'Add the login form' '2026-11-05T14:30:00'
    Commit-F 'src/Login.cs' "namespace Demo;`n`npublic sealed class Login`n{`n    public bool Check(string user) => !string.IsNullOrWhiteSpace(user);`n}`n" "Refuse blank user names`n`nA name of spaces only was accepted.`n`nCo-authored-by: Kim Case <kim@example.invalid>" '2026-11-06T16:45:00'
    Remove-Item Env:GIT_AUTHOR_NAME, Env:GIT_AUTHOR_EMAIL
    git switch -q master; At '2026-11-07T10:00:00'; git merge -q --no-ff feature/login -m "Merge branch 'feature/login'"
    At '2026-11-07T11:00:00'; git submodule --quiet add ../lib libs/lib 2>$null; git commit -q -m 'Add the library submodule'
    git switch -q -c feature/export; Commit-F 'src/Export.cs' "namespace Demo;`n`npublic static class Export`n{`n    public static string ToCsv(int[] values) => string.Join(',', values);`n}`n" 'Export to CSV' '2026-11-09T13:05:00'
    git switch -q master; git switch -q -c bugfix/readme; Commit-F 'README.md' "# Demo`n`nA tiny project.`n`nRun it with dotnet run.`n" 'Call the project tiny' '2026-11-09T15:00:00'
    git switch -q master; Commit-F 'src/Parser.cs' (& $parser "    // Spaces are trimmed.`n") 'Comment the parser' '2026-11-10T08:40:00'
    $png = [Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAYAAACNMs+9AAAAFUlEQVR42mNk+M9Qz0AEYBxVSF+FABJADveWkH6oAAAAAElFTkSuQmCC')
    [IO.File]::WriteAllBytes("$live\demo\logo.png", $png); Put 'docs/guide.txt' "line 1`nline 2`nline 3`nline 4`nline 5`nline 6`nline 7`nline 8`n"; git add -A; At '2026-11-10T12:00:00'; git commit -q -m 'Add a logo and a guide'
    git tag light-1
    git clone -q --bare . "$live\origin.git" 2>$null
    git remote add origin "$live\origin.git"; git fetch -q origin; git remote add backup "$live\backup.git"
    git branch -q -u origin/master master; git branch -q -u origin/feature/login feature/login
    git clone -q "$live\origin.git" "$live\other" 2>$null
    Push-Location "$live\other"; Guard; Commit-F 'docs/team.txt' "Alex`nSam`n" 'List the team' '2026-11-11T10:00:00'; git push -q 2>$null; Pop-Location
    git fetch -q origin
    Commit-F 'CHANGELOG.md' "## 1.1`n`n- Trimmed input.`n" 'Start the changelog' '2026-11-11T15:00:00'
    At '2026-11-12T09:00:00'; Put 'docs/guide.txt' "line 1 stashed`nline 2`nline 3`nline 4`nline 5`nline 6`nline 7`nline 8`n"; git stash push -q -m 'guide idea'
    At '2026-11-12T10:00:00'; Put 'scratch.txt' "untracked in stash`n"; Put 'README.md' "# Demo stashed`n"; git stash push -q -u -m 'with untracked'
    git worktree add -q "$live\demo-export" feature/export 2>$null
    # dirty working directory: staged, unstaged, both, deleted, renamed, untracked, ignored, dirty submodule
    Put 'README.md' "# Demo`n`nA small project.`n`nRun it with dotnet run, or dotnet test.`n"; git add README.md
    git mv CHANGELOG.md HISTORY.md
    Put 'src/Parser.cs' (& $parser "    // Spaces are trimmed.`n    // Signs are kept.`n")
    Remove-Item docs/guide.txt
    Put 'notes.txt' "To do: negative numbers.`n"; Put 'debug.log' "ignored`n"; Put 'bin/out.txt' "ignored`n"
    Put 'libs/lib/lib.txt' "one`ntwo`nthree`n"
    git format-patch -q -1 feature/export -o "$live\patches" | Out-Null
    Pop-Location
}
# Small repository with "ours" and "theirs" touching the same line.
function New-Small([scriptblock] $then) {
    New-Item -ItemType Directory -Force "$live\demo" | Out-Null
    Push-Location "$live\demo"; Guard
    git init -q; Commit-F 'a.txt' "base`n" 'Initial commit' '2026-12-01T10:00:00'; Commit-F 'b.txt' "b`n" 'Add b' '2026-12-02T10:00:00'
    git clone -q --bare . "$live\origin.git" 2>$null; git remote add origin "$live\origin.git"; git fetch -q; git branch -q -u origin/master
    git switch -q -c theirs; Commit-F 'a.txt' "theirs`n" 'Their change' '2026-12-03T10:00:00'; Commit-F 'c.txt' "c`n" 'Add c' '2026-12-03T11:00:00'
    git switch -q master; Commit-F 'a.txt' "ours`n" 'Our change' '2026-12-04T10:00:00'
    if ($then) { . $then }
    Pop-Location
}
$fixtures = @{
    rich = { New-Rich }
    clean = { New-Rich; Push-Location "$live\demo"; Guard; git reset -q --hard; git clean -fdxq; git -C libs/lib reset -q --hard; Pop-Location }
    small = { New-Small }
    merging = { New-Small { At '2026-12-05T10:00:00'; git merge -q theirs *> $null } }
    rebasing = { New-Small { At '2026-12-05T10:00:00'; git rebase theirs *> $null } }
    picking = { New-Small { At '2026-12-05T10:00:00'; git cherry-pick theirs~1 *> $null } }
    reverting = { New-Small { Commit-F 'a.txt' "more`n" 'More' '2026-12-05T10:00:00'; git revert --no-edit HEAD~1 *> $null } }
    patching = { New-Small { git format-patch -q -1 theirs~1 -o "$live\patches" | Out-Null; git am --3way (Get-ChildItem "$live\patches\*").FullName *> $null } }
    bisecting = { New-Small { git bisect start *> $null; git bisect bad *> $null; git bisect good HEAD~2 *> $null } }
    detached = { New-Small { git checkout -q --detach HEAD~1 } }
    empty = { New-Item -ItemType Directory -Force "$live\demo" | Out-Null; git init -q "$live\demo" }
    emptydirty = { New-Item -ItemType Directory -Force "$live\demo" | Out-Null; git init -q "$live\demo"; Set-Content "$live\demo\new.txt" 'x' }
    bare = { New-Small; Move-Item "$live\demo" "$live\src"; git clone -q --bare "$live\src" "$live\demo" 2>$null }
    norepo = { New-Item -ItemType Directory -Force "$live\demo" | Out-Null; Set-Content "$live\demo\new.txt" 'x' }
    deleted = { New-Small { git switch -q -c gone; git rm -q a.txt; git commit -q -m 'Remove a'; git switch -q master; git merge -q gone *> $null } }
    locked = { New-Small { Set-Content .git/index.lock '' } }
    gone = { New-Small { git push -q -u origin theirs 2>$null; git branch -q -u origin/theirs theirs; git push -q origin :theirs 2>$null; git fetch -q -p } }
}
function Reset-Live([string] $name) {
    if ($live -notlike "$env:TEMP\xplat-sbs*\*\live") { throw "bad live folder $live" }
    Remove-Item -Recurse -Force $live -ErrorAction SilentlyContinue
    for ($i = 0; (Test-Path $live) -and $i -lt 60; $i++) { Start-Sleep -Milliseconds 400; Remove-Item -Recurse -Force $live -ErrorAction SilentlyContinue }
    if (Test-Path $live) { throw "cannot clear $live" }
    $tpl = "$base\tpl\$name"
    $traced = $env:GIT_TRACE2_EVENT; $env:GIT_TRACE2_EVENT = $null; $env:GIT_CONFIG_GLOBAL = "$work\gitconfig"
    if (-not (Test-Path $tpl)) {
        New-Item -ItemType Directory -Force $live | Out-Null
        $ErrorActionPreference = 'Continue'; try { & $fixtures[$name] } finally { Remove-Item Env:GIT_AUTHOR_DATE, Env:GIT_COMMITTER_DATE -ErrorAction SilentlyContinue; $ErrorActionPreference = 'Stop' }
        robocopy $live $tpl /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    } else { robocopy $tpl $live /MIR /NFL /NDL /NJH /NJS /NP | Out-Null }
}
function Git-State {
    Push-Location "$live\demo"; if ((Get-Location).Path -ne "$live\demo") { throw 'not in demo' }
    $t = $env:GIT_TRACE2_EVENT; $env:GIT_TRACE2_EVENT = $null
    try {
        "HEAD: $(git symbolic-ref -q HEAD) $(git log -1 --format='%s' 2>$null)"
        git log --all --graph --format='%s %d <%an>' 2>$null
        'status:'; git status --porcelain=v1 -b --ignored 2>$null
        'stash:'; git stash list --format='%gd %s' 2>$null
        'branches:'; git for-each-ref --format='%(refname) %(upstream) %(subject)' 2>$null
        'worktrees:'; (git worktree list 2>$null) -replace '\b[0-9a-f]{7,40}\b', 'H'
        'in progress: ' + ((Get-ChildItem .git -Force -ErrorAction SilentlyContinue | ? Name -match '^(MERGE_HEAD|CHERRY_PICK_HEAD|REVERT_HEAD|rebase-.*|BISECT_LOG|index.lock)$' | % Name) -join ' ')
        'config:'; git config --local --list 2>$null | ? { $_ -notmatch '^core\.(bare|file|sym|ignorecase|repos)' }
    } finally { $env:GIT_TRACE2_EVENT = $t; Pop-Location }
}

# Both sides moved the submodule to commits of their own, so the merge stops on it.
$fixtures['submerge'] = {
    New-Item -ItemType Directory -Force "$live\lib" | Out-Null; Push-Location "$live\lib"; Guard
    git init -q; Commit-F 'lib.txt' "one`n" 'Library start' '2026-11-01T09:00:00'
    git switch -q -c left; Commit-F 'l.txt' "l`n" 'Library left' '2026-11-01T10:00:00'; git switch -q master; git switch -q -c right; Commit-F 'r.txt' "r`n" 'Library right' '2026-11-01T11:00:00'; git switch -q master; Pop-Location
    New-Item -ItemType Directory -Force "$live\demo" | Out-Null; Push-Location "$live\demo"; Guard
    git init -q; Commit-F 'a.txt' "base`n" 'Initial commit' '2026-12-01T10:00:00'; git submodule --quiet add ../lib lib 2>$null; At '2026-12-01T11:00:00'; git commit -q -m 'Add lib'
    git switch -q -c theirs; git -C lib checkout -q origin/right; At '2026-12-03T10:00:00'; git commit -q -am 'Lib right'
    git switch -q master; git submodule --quiet update; git -C lib checkout -q origin/left; At '2026-12-04T10:00:00'; git commit -q -am 'Lib left'
    At '2026-12-05T10:00:00'; git merge -q theirs *> $null; Pop-Location }

# Worktrees in every state: current, other, locked with a reason, and one whose folder was deleted.
$fixtures['worktrees'] = {
    New-Small; Push-Location "$live\demo"; Guard
    git worktree add -q "$live\wt-other" -b other 2>$null
    git worktree add -q "$live\wt-locked" -b locked-one 2>$null; git worktree lock --reason 'on a USB disk' "$live\wt-locked"
    git worktree add -q "$live\wt-gone" -b gone-one 2>$null; Remove-Item -Recurse -Force "$live\wt-gone"
    Pop-Location }
