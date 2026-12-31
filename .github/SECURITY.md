# Security policy of Git Extensions XK

This policy is for **Git Extensions XK**, the cross-platform fork in this repository. The
[`SECURITY.md`](../SECURITY.md) at the root is the policy of [Git Extensions](https://github.com/gitextensions/gitextensions)
itself, a separate project with its own maintainers.

## Supported versions

Security fixes are made in the current source of this repository and come with the next packages. Older packages are not
patched: please check that the problem still exists in the newest version before you report it.

## Reporting a vulnerability

**Please do not report a vulnerability in a public issue, discussion or pull request.**

Report it privately with GitHub's
[private vulnerability reporting](https://github.com/KProskurdin/gitextensions/security/advisories/new): the **Report a
vulnerability** button on this repository's [Security tab](https://github.com/KProskurdin/gitextensions/security). If the
button is not there, open an [issue](https://github.com/KProskurdin/gitextensions/issues) that only asks for a private
contact, without any details of the vulnerability.

Please include as much of this as you can:

- the version of Git Extensions XK, the package you installed, and your operating system with its version;
- the kind of problem, such as command injection, code execution, path traversal or exposed credentials;
- the steps to reproduce it, with any repository, configuration or files they need;
- what an attacker could do with it.

## Where to report what

| The problem is in | Report it to |
|---|---|
| Git Extensions XK only: its user interface, its Linux and macOS support, its packages | This repository |
| Git Extensions too | [Git Extensions](https://github.com/gitextensions/gitextensions/security/policy), privately as its policy says; this app shares much of its code and gets the fix from there |
| Git, or a tool the app starts, such as a merge tool, an SSH client or a credential helper | The project of that program |

If you are not sure which one it is, report it here.

## What to expect

Reports are handled as time allows, so there is no promised time for an answer or a fix. A confirmed vulnerability is fixed
before its details are published, in a
[security advisory](https://github.com/KProskurdin/gitextensions/security/advisories) that credits you unless you prefer
otherwise. Please allow a reasonable time for the fix before you publish it yourself.
