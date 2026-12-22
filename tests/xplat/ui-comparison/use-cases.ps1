# The use cases: $ops[name] = @{ f = repository (fixtures.ps1); pre = extra git commands before the start; v = command line, or
# m = menu path in the main window (neither: the main window itself); do = the steps }. capture-use-cases.ps1 has the step
# functions; report/use-cases.txt has a title and the steps in words for each name.
$tagOnServer = { git -C ../other tag new-remote-tag; git -C ../other push -q origin new-remote-tag }
$ops['branch'] = @{ f = 'rich'; v = 'branch'; do = { param($h) Fld $h 1 0 'topic/new'; Go $h 'Create branch' 0 } }
$ops['branch-exists'] = @{ f = 'rich'; v = 'branch'; do = { param($h) Fld $h 1 0 'feature/login'; Go $h 'Create branch' 0 } }
$ops['branch-badname'] = @{ f = 'rich'; v = 'branch'; do = { param($h) Fld $h 1 0 'bad name~1'; Go $h 'Create branch' 0 } }
$ops['branch-orphan'] = @{ f = 'clean'; v = 'branch'; do = { param($h) Fld $h 1 0 'lonely'; Tick $h 'Create orphan'; Go $h 'Create branch' 0 } }
$ops['tag-light'] = @{ f = 'rich'; v = 'tag'; do = { param($h) Fld $h 1 0 'v2'; Go $h 'Create tag' } }
$ops['tag-push'] = @{ f = 'rich'; v = 'tag'; do = { param($h) Fld $h 1 0 'v2'; Tick $h 'Push tag to*'; Go $h 'Create tag' } }
$ops['tag-empty'] = @{ f = 'rich'; v = 'tag'; do = { param($h) Go $h 'Create tag' } }
$ops['checkout-clean'] = @{ f = 'clean'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Go $h 'Checkout' } }
$ops['checkout-dirty'] = @{ f = 'rich'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Go $h 'Checkout' } }
$ops['checkout-dirty-merge'] = @{ f = 'rich'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Tick $h 'Merge'; Go $h 'Checkout' } }
$ops['checkout-dirty-stash'] = @{ f = 'rich'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Tick $h 'Stash'; Go $h 'Checkout' } }
$ops['checkout-dirty-reset'] = @{ f = 'rich'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Tick $h 'Reset'; Go $h 'Checkout' } }
$ops['checkout-remote'] = @{ f = 'clean'; v = 'checkout'; do = { param($h) Tick $h 'Remote branch'; Start-Sleep 3
  if ($av) { Fld $h 0 0 'origin/bugfix/readme' }
  else { # upstream takes a typed remote branch only after a real selection in the list
    $n = [IntPtr](@(El $h @('ComboBox') { param($x) $x.Current.IsEnabled }))[0].Current.NativeWindowHandle; [Sbs]::PostMessageW($n, 0x14E, 0, 0) | Out-Null; Start-Sleep 1; [Sbs]::PostMessageW($n, 0x2111, [IntPtr](1 -shl 16), $n) | Out-Null }
  Start-Sleep 2; See 'dialog'; Go $h 'Checkout'; Watch 12 3 } }
$ops['checkout-bad'] = @{ f = 'clean'; v = 'checkout'; do = { param($h) Fld $h 0 0 'nowhere'; Go $h 'Checkout' } }
$ops['checkoutrev'] = @{ f = 'clean'; v = 'checkoutrevision'; do = { param($h) Fld $h 0 0 'v1.0'; Go $h 'Checkout' 0 } }
$ops['merge-noff'] = @{ f = 'clean'; v = 'merge'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Tick $h 'Always create*'; Go $h 'Merge' } }
$ops['merge-ff'] = @{ f = 'clean'; v = 'merge'; pre = { git switch -q -c behind HEAD~2 }; do = { param($h) Fld $h 0 0 'master'; Go $h 'Merge' } }
$ops['merge-nocommit'] = @{ f = 'clean'; v = 'merge'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Tick $h 'Do not commit'; Go $h 'Merge' } }
$ops['merge-conflict'] = @{ f = 'small'; v = 'merge'; do = { param($h) Fld $h 0 0 'theirs'; Go $h 'Merge' } }
$ops['rebase'] = @{ f = 'clean'; v = 'rebase'; pre = { git switch -q bugfix/readme }; do = { param($h) Fld $h 0 0 'master'; Go $h 'Rebase' 0 } }
$ops['rebase-dirty'] = @{ f = 'rich'; v = 'rebase'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Go $h 'Rebase' 0 } }
$ops['rebase-conflict'] = @{ f = 'small'; v = 'rebase'; do = { param($h) Fld $h 0 0 'theirs'; Go $h 'Rebase' 0 } }
$ops['stash-all'] = @{ f = 'rich'; v = 'stash'; do = { param($h) Go $h 'Stash all changes' } }
$ops['stash-untracked'] = @{ f = 'rich'; v = 'stash'; do = { param($h) Tick $h 'Include untracked files'; Go $h 'Stash all changes' } }
$ops['stash-keep'] = @{ f = 'rich'; v = 'stash'; do = { param($h) Tick $h 'Keep index'; Go $h 'Stash all changes' } }
$ops['stash-drop'] = @{ f = 'rich'; v = 'stash'; do = { param($h) Go $h 'Drop Selected Stash'; Watch 8 2; Yes } }
$ops['stash-apply'] = @{ f = 'clean'; v = 'stash'; do = { param($h) Go $h 'Apply Selected Stash' } }
$ops['stash-apply-dirty'] = @{ f = 'rich'; v = 'stash'; do = { param($h) Go $h 'Apply Selected Stash' } }
$ops['checkoutrev-enter'] = @{ f = 'clean'; v = 'checkoutrevision'; do = { param($h) Fld $h 0 0 'v1.0'; [Sb2]::Key($h, 0x0D) } }
$ops['enter-on-checkbox'] = @{ f = 'clean'; v = 'branch'; do = { param($h) Fld $h 1 0 'lonely'; Tick $h 'Create orphan'; $e = (@(El $h @('CheckBox') { param($x) $true }))[$(if ($av) { 1 } else { 0 })]; [Sb2]::Key((HostWin $e), 0x0D) } }
$ops['rebase-conflict-ok'] = @{ f = 'small'; v = 'rebase'; do = { param($h) Fld $h 0 0 'theirs'; Go $h 'Rebase' 0; Watch 10 3; Ans 'OK' } }
$ops['merge-conflict-ok'] = @{ f = 'small'; v = 'merge'; do = { param($h) Fld $h 0 0 'theirs'; Go $h 'Merge'; Watch 10 3; if ([Sbs]::Title((Top $p)) -like 'Error*') { if ($av) { See 'asked'; Go (Top $p) 'OK' } else { Ans 'OK' } }; Watch 8 3 } }
$ops['cherry'] = @{ f = 'clean'; do = { param($h) GridDo 'Call the project tiny' 'Cherry pick*'; $t = Top $p; See 'dialog'; Go $t 'Cherry pick' 0; Watch 14 3 } }
$ops['cherry-auto'] = @{ f = 'clean'; do = { param($h) GridDo 'Call the project tiny' 'Cherry pick*'; $t = Top $p; Tick $t 'Automatically create a commit'; Tick $t 'Add commit reference*'; Go $t 'Cherry pick' 0; Watch 14 3 } }
$ops['cherry-conflict'] = @{ f = 'small'; do = { param($h) GridDo 'Their change' 'Cherry pick*'; $t = Top $p; Go $t 'Cherry pick' 0; Watch 14 3 } }
$ops['revert'] = @{ f = 'clean'; do = { param($h) GridDo 'Comment the parser' 'Revert*'; $t = Top $p; See 'dialog'; Go $t 'Revert this commit' 0; Watch 14 3 } }
$ops['revert-merge'] = @{ f = 'clean'; do = { param($h) GridDo 'Merge branch*' 'Revert*'; See 'dialog' } }
$ops['reset-soft'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Reset current branch*'; $t = Top $p; See 'dialog'; Tick $t 'Soft*'; Go $t 'OK' 0; Watch 14 3 } }
$ops['reset-mixed'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Reset current branch*'; $t = Top $p; Tick $t 'Mixed*'; Go $t 'OK' 0; Watch 14 3 } }
$ops['reset-hard'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Reset current branch*'; $t = Top $p; Tick $t 'Hard*'; Go $t 'OK' 0; Watch 14 3; Yes } }
$ops['reset-other'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Reset another branch*'; See 'dialog' } }
$ops['fixup'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Advanced>Create a fixup*'; See 'dialog' } }
$ops['squash'] = @{ f = 'rich'; do = { param($h) GridDo 'Comment the parser' 'Advanced>Create a squash*'; See 'dialog' } }
$ops['reword'] = @{ f = 'clean'; do = { param($h) GridDo 'Comment the parser' 'Advanced>Reword*'; See 'dialog' } }
$ops['edit-commit'] = @{ f = 'clean'; do = { param($h) GridDo 'Comment the parser' 'Advanced>Edit commit'; See 'dialog' } }
$ops['branch-here'] = @{ f = 'clean'; do = { param($h) GridDo 'Explain how' 'Create new branch*'; $t = Top $p; Fld $t 1 0 'old'; Go $t 'Create branch' 0; Watch 14 3 } }
$ops['checkout-commit'] = @{ f = 'clean'; do = { param($h) GridDo 'Explain how' 'Checkout this*'; $t = Top $p; if ($t -ne $main) { See 'dialog'; Go $t 'Checkout' 0 }; Watch 14 3 } }
$ops['rebase-on'] = @{ f = 'clean'; pre = { git switch -q bugfix/readme }; do = { param($h) GridDo 'Add a logo and a guide' 'Rebase current branch on*>*elected*'; Watch 14 3 } }
$ops['rebase-on-i'] = @{ f = 'clean'; pre = { git switch -q bugfix/readme }; do = { param($h) GridDo 'Add a logo and a guide' 'Rebase current branch on*>*nteractive*'; See 'dialog' } }
$ops['commit'] = @{ f = 'rich'; v = 'commit'; do = { param($h) Msg $h 'Update the readme'; Go $h 'Commit' 0 -Last; Watch 14 3 } }
$ops['commit-empty'] = @{ f = 'rich'; v = 'commit'; do = { param($h) Go $h 'Commit' 0 -Last; Watch 10 3; See 'asked' } }
$ops['commit-nothing'] = @{ f = 'clean'; v = 'commit'; do = { param($h) Msg $h 'Nothing'; Go $h 'Commit' 0 -Last; Watch 10 3; See 'asked' } }
$ops['commit-unstaged'] = @{ f = 'rich'; v = 'commit'; pre = { git reset -q }; do = { param($h) Msg $h 'All of it'; Go $h 'Commit' 0 -Last; Watch 10 3; See 'asked' } }
$ops['commit-amend'] = @{ f = 'rich'; v = 'commit'; do = { param($h) Tick $h 'Amend commit'; Watch 6 2; See 'ticked'; Go $h 'Commit' 0 -Last; Watch 14 3; See 'asked' } }
$ops['commit-push'] = @{ f = 'rich'; v = 'commit'; do = { param($h) Msg $h 'Update the readme'; Go $h 'Commit & push' 1; Watch 20 4; See 'asked' } }
$ops['stage-file'] = @{ f = 'rich'; v = 'commit'; do = { param($h) File $h '*notes.txt'; Go $h 'Stage'; Watch 8 3 } }
$ops['stage-deleted'] = @{ f = 'rich'; v = 'commit'; do = { param($h) File $h '*guide.txt'; Go $h 'Stage'; Watch 8 3 } }
$ops['stage-submodule'] = @{ f = 'rich'; v = 'commit'; do = { param($h) File $h '*lib'; Go $h 'Stage'; Watch 8 3 } }
$ops['unstage-file'] = @{ f = 'rich'; v = 'commit'; do = { param($h) File $h 'README.md*'; Go $h 'Unstage'; Watch 8 3 } }
$ops['unstage-rename'] = @{ f = 'rich'; v = 'commit'; do = { param($h) File $h 'HISTORY.md*'; Go $h 'Unstage'; Watch 8 3 } }
$ops['commit-detached'] = @{ f = 'detached'; v = 'commit'; pre = { Set-Content d.txt 'x'; git add d.txt }; do = { param($h) Msg $h 'On no branch'; Go $h 'Commit' 0 -Last; Watch 10 3; See 'asked' } }
$ops['commit-merging'] = @{ f = 'merging'; v = 'commit'; pre = { Set-Content a.txt 'solved'; git add a.txt }; do = { param($h) See 'window'; Go $h 'Commit' 0 -Last; Watch 14 3 } }
$ops['commit-first'] = @{ f = 'emptydirty'; v = 'commit'; pre = { git add -A }; do = { param($h) Msg $h 'First'; Go $h 'Commit' 0 -Last; Watch 14 3 } }
$ops['commit-locked'] = @{ f = 'locked'; v = 'commit'; pre = { Set-Content d.txt 'x' }; do = { param($h) File $h '*d.txt'; Go $h 'Stage'; Watch 10 3; See 'asked' } }
$ops['push-ok'] = @{ f = 'clean'; v = 'push'; pre = { git reset -q --hard origin/master; Set-Content z.txt z; git add z.txt; git commit -q -m z }; do = { param($h) Go $h 'Push' 99; Watch 20 4 } }
$ops['push-new'] = @{ f = 'clean'; v = 'push'; pre = { git switch -q -c fresh }; do = { param($h) Go $h 'Push' 99; Watch 8 3; Yes; Watch 8 3; $t = Top $p; if ($t -and [Sbs]::Title($t) -notlike 'Push (*') { Yes } } }
$ops['push-rejected'] = @{ f = 'clean'; v = 'push'; do = { param($h) Go $h 'Push' 99; Watch 20 4; See 'asked' } }
$ops['push-othername'] = @{ f = 'clean'; pre = { git switch -q -c mine origin/feature/export; Set-Content z.txt z; git add z.txt; git commit -q -m z }; v = 'push'; do = { param($h) See 'dialog'; Go $h 'Push' 99; Watch 20 4; See 'asked' } }
$ops['commitpush-othername'] = @{ f = 'clean'; pre = { git switch -q -c mine origin/feature/export; Set-Content z.txt z; git add z.txt }; v = 'commit'; do = { param($h) Msg $h 'z'; Go $h 'Commit & push' 1; Watch 20 4; See 'asked' } }
$ops['pull-merge'] = @{ f = 'clean'; v = 'pull'; do = { param($h) Go $h 'Pull' 0; Watch 25 5; See 'asked' } }
$ops['pull-fetch'] = @{ f = 'clean'; v = 'pull'; do = { param($h) Tick $h 'Do not merge*'; Go $h 'Fetch' 0; Watch 20 4 } }
$ops['pull-prune'] = @{ f = 'clean'; v = 'pull'; do = { param($h) Tick $h 'Do not merge*'; Tick $h 'Prune remote branches'; Go $h 'Fetch' 0; Watch 20 4 } }
$ops['cleanup-preview'] = @{ f = 'rich'; v = 'cleanup'; do = { param($h) Go $h 'Preview' 0; Watch 8 3; See 'preview' } }
$ops['cleanup'] = @{ f = 'rich'; v = 'cleanup'; do = { param($h) Go $h 'Cleanup' 1; Watch 10 3; Yes } }
$ops['clone'] = @{ f = 'clean'; v = 'clone'; do = { param($h) Go $h 'Clone'; Watch 20 5; See 'asked' } }
$ops['init'] = @{ f = 'norepo'; v = 'init .'; do = { param($h) See 'dialog'; Go $h 'Create'; Watch 10 3 } }
$ops['init-again'] = @{ f = 'clean'; v = 'init .'; do = { param($h) Go $h 'Create'; Watch 10 3 } }
$ops['revertfile'] = @{ f = 'rich'; v = 'revert src/Parser.cs'; do = { param($h) Go $h 'Reset'; Watch 10 3 } }
$ops['addfiles'] = @{ f = 'rich'; v = 'addfiles'; do = { param($h) See 'dialog'; Go $h 'Add files'; Watch 10 3 } }
$ops['applypatch'] = @{ f = 'clean'; v = 'applypatch'; do = { param($h) $q = (Get-ChildItem "$live\patches\*")[0].FullName; Fld $h 0 0 $q; Go $h 'Apply patch'; Watch 12 4 } }
$ops['applypatch-dir'] = @{ f = 'clean'; v = 'applypatch'; do = { param($h) Tick $h 'Patch directory'; Start-Sleep 1; Fld $h 0 0 "$live\patches"; Go $h 'Apply patch'; Watch 12 4 } }
$ops['formatpatch-none'] = @{ f = 'clean'; v = 'formatpatch'; do = { param($h) Go $h 'Create patch(es)'; Watch 8 3; See 'asked' } }
$ops['remote-add'] = @{ f = 'clean'; v = 'remotes'; do = { param($h) See 'dialog' } }
$ops['tb-push-othername'] = @{ f = 'clean'; pre = { git switch -q -c mine origin/feature/export; Set-Content z.txt z; git add z.txt; git commit -q -m z }; do = { param($h) $e = (@(El $h @('Button') { param($x) (Tidy $x.Current.Name) -match '^1↑$' }))[0]; ClickEl $e; Watch 12 4; if ($av) { Yes } else { Go (Top $p) 'Push'; Watch 15 4 } } }
$ops['tb-push-new'] = @{ f = 'clean'; pre = { git switch -q -c fresh; git config --unset branch.fresh.remote }; do = { param($h) [Sb2]::Combo($h, 0x26, $true, $false, $false); Watch 20 4; See 'asked' } }
$ops['left-checkout'] = @{ f = 'clean'; do = { param($h) LeftDo @('bugfix') 'readme*' 'Checkout branch...' ; See 'asked' } }
$ops['left-rename'] = @{ f = 'clean'; do = { param($h) LeftDo @('bugfix') 'readme*' 'Rename branch...'; $t = Top $p; See 'dialog'; Fld $t 0 0 'bugfix/other'; Go $t 'Rename' 0; Watch 12 3 } }
$ops['left-delete'] = @{ f = 'clean'; do = { param($h) LeftDo @('bugfix') 'readme*' 'Delete branch...'; $t = Top $p; See 'dialog'; Go $t 'Delete' 0; Watch 8 3; Yes } }
$ops['left-merge'] = @{ f = 'clean'; do = { param($h) LeftDo @('bugfix') 'readme*' 'Merge into current branch...'; See 'dialog' } }
$ops['left-rebase'] = @{ f = 'clean'; do = { param($h) LeftDo @('bugfix') 'readme*' 'Rebase current branch on*'; See 'dialog' } }
$ops['left-tag-delete'] = @{ f = 'clean'; do = { param($h) LeftDo @('Tags') 'light-1*' 'Delete tag...'; $t = Top $p; See 'dialog'; Go $t 'Delete' 0; Watch 12 3; See 'asked' } }
$ops['left-remote-fetch'] = @{ f = 'clean'; do = { param($h) LeftDo @() 'origin' 'Fetch' } }
$ops['left-remote-prune'] = @{ f = 'clean'; do = { param($h) LeftDo @() 'origin' 'Fetch and prune' } }
$ops['left-remote-off'] = @{ f = 'clean'; do = { param($h) LeftDo @() 'origin' 'Deactivate'; See 'asked' } }
$ops['left-stash-pop'] = @{ f = 'clean'; do = { param($h) LeftDo @('Stashes') '*@{0}*' 'Pop stash'; See 'asked' } }
$ops['left-stash-drop'] = @{ f = 'clean'; do = { param($h) LeftDo @('Stashes') '*@{0}*' 'Drop stash...'; Yes } }
$ops['left-wt-delete'] = @{ f = 'clean'; do = { param($h) LeftDo @('Worktrees') 'demo-export*' 'Delete worktree...'; Yes } }
$ops['left-sub-update'] = @{ f = 'rich'; do = { param($h) LeftDo @() 'lib (*' 'Update'; See 'asked' } }
$ops['left-sub-reset'] = @{ f = 'rich'; do = { param($h) LeftDo @() 'lib (*' 'Reset'; Watch 12 3; $t = Top $p; See 'question'; Go $t 'Reset'; Watch 10 3 } }
$ops['m-undo'] = @{ f = 'clean'; do = { param($h) Menu 'Commands>Undo last commit...'; Watch 8 2; Yes } }
$ops['m-prune'] = @{ f = 'clean'; do = { param($h) Menu 'Repository>Git maintenance>Compress git database'; Watch 15 4; See 'asked' } }
$ops['m-lock'] = @{ f = 'locked'; do = { param($h) Menu 'Repository>Git maintenance>Delete index.lock'; Watch 8 3; See 'asked' } }
$ops['m-sub-update'] = @{ f = 'rich'; do = { param($h) Menu 'Repository>Update all submodules'; Watch 15 4; See 'asked' } }
$ops['m-sub-sync'] = @{ f = 'rich'; do = { param($h) Menu 'Repository>Synchronize all submodules'; Watch 15 4; See 'asked' } }
$ops['m-stash'] = @{ f = 'rich'; do = { param($h) [Sb2]::Combo($h, 0x26, $true, $false, $true); Watch 12 4 } }
$ops['m-pop'] = @{ f = 'clean'; do = { param($h) [Sb2]::Combo($h, 0x28, $true, $false, $true); Watch 12 4 } }
$ops['tags-left-fetch'] = @{ f = 'clean'; pre = $tagOnServer; do = { param($h) LeftDo @() 'origin' 'Fetch' } }
$ops['tags-menu-fetch'] = @{ f = 'clean'; pre = $tagOnServer; do = { param($h) $e = (@(El $h @('SplitButton', 'Button') { param($x) (Tidy $x.Current.Name) -like 'Pull*' }))[0]; ClickEl $e 0.9; Start-Sleep 1; $m = Find-Any 'Fetch' @('MenuItem'); ClickEl $m; Watch 15 4 } }
$ops['tags-menu-merge'] = @{ f = 'clean'; pre = $tagOnServer; do = { param($h) $e = (@(El $h @('SplitButton', 'Button') { param($x) (Tidy $x.Current.Name) -like 'Pull*' }))[0]; ClickEl $e 0.9; Start-Sleep 1; $m = Find-Any 'Pull - merge' @('MenuItem'); if (-not $m) { $m = Find-Any '*merge*' @('MenuItem') -like }; ClickEl $m; Watch 20 4; See 'asked' } }
$ops['conf-ours'] = @{ f = 'merging'; v = 'mergeconflicts'; do = { param($h) See 'window'; CtxDo (ConfRow $h) 'Choose local*' 0.3; Watch 12 3; See 'after' } }
$ops['conf-reset'] = @{ f = 'merging'; v = 'mergeconflicts'; do = { param($h) Go $h 'Reset'; Watch 8 3; Yes } }
$ops['conf-mark'] = @{ f = 'merging'; v = 'mergeconflicts'; pre = { Set-Content a.txt 'solved' }; do = { param($h) CtxDo (ConfRow $h) 'Mark*solved*' 0.3; Watch 12 3; See 'after' } }
$ops['banner-abort'] = @{ f = 'merging'; do = { param($h) Go $h 'Abort'; Watch 8 3; Yes } }
$ops['banner-rebase-abort'] = @{ f = 'rebasing'; do = { param($h) Go $h 'Abort'; Watch 8 3; Yes } }
$ops['banner-resolve'] = @{ f = 'merging'; do = { param($h) Go $h 'Resolve...'; Watch 8 3; See 'window' } }
$ops['banner-continue'] = @{ f = 'rebasing'; pre = { Set-Content a.txt 'solved'; git add a.txt }; do = { param($h) See 'main'; Go $h 'Continue'; Watch 15 4 } }
$ops['banner-cherry-abort'] = @{ f = 'picking'; do = { param($h) Go $h 'Abort'; Watch 8 3; Yes } }
$ops['bisect-good'] = @{ f = 'bisecting'; do = { param($h) Menu 'Commands>Bisect...'; Start-Sleep 2; $t = Top $p; See 'dialog'; Go $t 'Mark current revision good'; Watch 12 3; See 'after' } }
$ops['bisect-stop'] = @{ f = 'bisecting'; do = { param($h) Menu 'Commands>Bisect...'; Start-Sleep 2; $t = Top $p; Go $t 'Stop bisect'; Watch 12 3 } }
$ops['bisect-start'] = @{ f = 'clean'; do = { param($h) Menu 'Commands>Bisect...'; Start-Sleep 2; $t = Top $p; Go $t 'Start bisect'; Watch 12 3; See 'after' } }
$ops['detached-commitpush'] = @{ f = 'detached'; v = 'commit'; pre = { Set-Content d.txt 'x'; git add d.txt }; do = { param($h) See 'window'; Msg $h 'm'; Go $h 'Commit & push' 1; Watch 12 3; Yes } }
$ops['pull-dirty-rebase'] = @{ f = 'rich'; v = 'pull --rebase'; do = { param($h) Go $h 'Pull' 0; Watch 25 5; See 'asked' } }
$ops['left-remote-branch-delete'] = @{ f = 'clean'; do = { param($h) $o = Node 'origin'; Open-Node $o; $b = @(Node 'bugfix' 1)[0]; Open-Node $b; $e = Node 'readme*' 1; if (-not $e) { $e = Node 'readme*' }; ClickEl (NodeText $e); Start-Sleep -Milliseconds 700; CtxDo (NodeText $e) 'Delete remote branch...' 0.5; Watch 10 3; See 'dialog' } }
$ops['amend-yes'] = @{ f = 'clean'; v = 'commit'; pre = { git add -A; Set-Content n.txt n; git add n.txt }; do = { param($h) Tick $h 'Amend commit'; Watch 6 2; Go $h 'Commit' 0 -Last; Watch 8 3; Yes } }
$ops['sub-yes'] = @{ f = 'clean'; v = 'checkout'; do = { param($h) Fld $h 0 0 'bugfix/readme'; Go $h 'Checkout'; Watch 12 4; Yes } }
$ops['key-f12'] = @{ f = 'clean'; do = { param($h) KK $h 0x7B '' } }
$ops['key-findfile'] = @{ f = 'clean'; do = { param($h) KK $h 0x46 'CS'; See 'window' } }
$ops['key-compare-wd'] = @{ f = 'clean'; do = { param($h) KK $h 0x44 'C' } }
$ops['key-fixup'] = @{ f = 'clean'; do = { param($h) KK $h 0x58 'C' } }
$ops['key-f2'] = @{ f = 'clean'; do = { param($h) KK $h 0x71 '' } }
$ops['key-del'] = @{ f = 'clean'; do = { param($h) KK $h 0x2E '' } }
$ops['key-cur-all'] = @{ f = 'clean'; do = { param($h) KK $h 0x55 'CS'; Reset-Trace; KK $h 0x41 'CS'; Reset-Trace; KK $h 0x4C 'CS'; Reset-Trace; KK $h 0x53 'CS'; Reset-Trace; KK $h 0x4D 'CS'; Reset-Trace; KK $h 0x52 'CS' } }
$ops['key-artificial'] = @{ f = 'clean'; do = { param($h) KK $h 0xE2 'C' } }
$ops['key-quickpush'] = @{ f = 'clean'; pre = { git reset -q --hard origin/master; git commit -q --allow-empty -m z }; do = { param($h) [Sb2]::Combo($h, 0x26, $true, $true, $false); Watch 15 4 } }
$ops['fk-stage'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*notes.txt' 0x53 } }
$ops['fk-unstage'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h 'README.md*' 0x55 } }
$ops['fk-reset'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*Parser.cs*' 0x52; See 'asked' } }
$ops['fk-delete'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*notes.txt' 0x2E; See 'asked' } }
$ops['fk-history'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*Parser.cs*' 0x48 } }
$ops['fk-edit'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*notes.txt' 0x73; See 'asked' } }
$ops['fk-stageall'] = @{ f = 'rich'; v = 'commit'; do = { param($h) FK $h '*notes.txt' 0x53 'C' } }
$ops['fk-commit'] = @{ f = 'rich'; v = 'commit'; do = { param($h) Msg $h 'By keys'; $e = (@(El $h @('Document', 'Edit') { param($x) $x.Current.IsEnabled }))[-1]; [Sb2]::Combo($(if ($av) { $h } else { HostWin $e }), 0x0D, $true, $false, $false); Watch 12 4 } }
$ops['fk-esc'] = @{ f = 'rich'; v = 'commit'; do = { param($h) [Sb2]::Key($h, 0x1B); Watch 6 3 } }
$ops['dk-blame'] = @{ f = 'rich'; do = { param($h) Pick 'Comment the parser'; [Sb2]::Combo($(if ($av) { $h } else { HostWin (Row 'Comment the parser') }), 0x33, $true, $false, $false); Start-Sleep 3; FK $h '*Parser.cs*' 0x42; See 'after' } }
$ops['dk-tree'] = @{ f = 'rich'; do = { param($h) Pick 'Comment the parser'; [Sb2]::Combo($(if ($av) { $h } else { HostWin (Row 'Comment the parser') }), 0x33, $true, $false, $false); Start-Sleep 3; FK $h '*Parser.cs*' 0x54; See 'after' } }
$ops['nothing-staged'] = @{ f = 'rich'; v = 'commit'; pre = { git reset -q }; do = { param($h) Msg $h 'm'; Go $h 'Commit' 0 -Last; Watch 10 3; $script:shot++; [Sbs]::Size((Top $p), 900, 700); See 'asked' } }
$ops['commit-new-repository'] = @{ f = 'emptydirty'; v = 'commit'; do = { param($h) Watch 12 3; See 'first'; $t = Top $p; if ("$t" -ne "$h") { Go $t 'OK'; Watch 10 3; See 'after' } } }
$ops['key-remote'] = @{ f = 'clean'; do = { param($h) KK $h 0x52 'CS'; ClickEl $(if ($av) { Row 'Comment the parser' } else { GridRow 10 'x' }) 0.45; Start-Sleep 2; See 'again' $h } }
$ops['key-first'] = @{ f = 'clean'; do = { param($h) KK $h 0x53 'CS' } }
$ops['key-nomerge'] = @{ f = 'clean'; do = { param($h) KK $h 0x4D 'CS' } }
