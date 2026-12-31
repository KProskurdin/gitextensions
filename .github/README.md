![Git Extensions logo](../setup/assets/Logo/git-extensions-logo-128px.png)

# Git Extensions XK

Git Extensions XK is a graphical user interface for git on **Windows, Linux and macOS**. It is a cross-platform fork of
[Git Extensions](https://github.com/gitextensions/gitextensions): the same git engine, plugins, themes and translations, with
a new user interface built on [Avalonia](https://avaloniaui.net/) that follows the Windows app's windows and menus.

It is a separate app. It installs and runs beside Git Extensions, with its own name, executable (`GitExtensionsXK`) and
settings. It is not made or supported by the Git Extensions team: report its problems in
[this repository](https://github.com/KProskurdin/gitextensions/issues), not in theirs, and vulnerabilities privately, as the
[security policy](SECURITY.md) says.

## In short

- **What it does:** commits, the revision graph, diffs, blame and file history, branches, tags and stashes, merge and rebase
  with conflicts, remotes, submodules, worktrees, scripts and hotkeys, light and dark themes.
- **Plugins:** all plugins that come with Git Extensions are included. Third-party plugins with Windows Forms
  windows do not load.
- **Left out:** the Windows Explorer menu and the Visual Studio extension are not part of this app; they come with Git
  Extensions.
- **Kept up to date:** new versions of Git Extensions are merged in regularly.

## Build and run

You need the .NET SDK that [`global.json`](../global.json) names, and git.

```shell
git submodule update --init --recursive
dotnet build GitExtensions.xk.slnx
dotnet run --project src/xk/GitExtensions.XK.App -- <repository folder>
```

[`docs/xk/MACOS.md`](../docs/xk/MACOS.md) has the setup for a Mac.

## Packages

`src/xk/eng/publish-app.sh <runtime id>` packs the app for one system. The runtime ids are `win-x64`, `win-arm64`,
`linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`.

| System | Packages |
|---|---|
| Windows | `.zip`, per-user `.msi` |
| Linux | `.tar.gz`, AppImage, `.deb`, `.rpm` |
| macOS | `.app` in a `.zip` and a `.dmg` |

The macOS app is not notarized, so a downloaded copy needs `xattr -dr com.apple.quarantine "Git Extensions XK.app"`.

## Settings

| System | Folder |
|---|---|
| Windows | `%APPDATA%\GitExtensionsXK`, `%LOCALAPPDATA%\GitExtensionsXK` and `HKCU\Software\GitExtensionsXK` |
| Linux | `~/.config/GitExtensionsXK` and `~/.local/share/GitExtensionsXK` |
| macOS | `~/Library/Application Support/GitExtensionsXK` |

The settings of an installed Git Extensions are neither read nor changed. The settings a repository keeps for its team
(`GitExtensions.settings` in the repository) are read by both apps.

## Documentation

- [`docs/xk/PLAN.md`](../docs/xk/PLAN.md): how the fork is built and stays mergeable with upstream
- [`docs/xk/PORTING-MAP.md`](../docs/xk/PORTING-MAP.md): what is ported, and how it differs from the Windows app
- [Git Extensions' manual](https://git-extensions-documentation.readthedocs.org/): most of it applies here too
- [`README.md`](../README.md): the readme of Git Extensions itself, with a note at its top that leads here

## License

[GPL v3](../LICENSE.md), as Git Extensions, whose [contributors](../contributors.txt) wrote most of what this app is built on.
