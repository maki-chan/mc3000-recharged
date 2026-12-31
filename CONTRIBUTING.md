# Contributing to MC3000 Recharged

Thanks for your interest in improving MC3000 Recharged, an unofficial, open-source app for the SkyRC MC3000 battery charger. This project is not affiliated with SkyRC.

## Reporting bugs

Report vulnerabilities privately, see [SECURITY.md](SECURITY.md). For everything else, search the existing issues first. If your problem is new, open an issue with steps to reproduce it, what you expected and what happened instead. Please include:

- the app version or commit
- your operating system and its version
- the charger's firmware version
- the battery type (for example LiIon, NiMH or LTO) and the charging mode

## Suggesting features

Open an issue and discuss the idea before you write code. This avoids work on changes that do not fit the project. Small fixes can go straight to a pull request.

## Pull requests

`main` is the branch for development. It only changes through pull requests, also for the maintainer:

1. Create a short-lived branch from `main`, in your fork if you cannot push to this repository. Name it after its topic, for example `feature/recordings` or `fix/lost-connection`.
2. Keep the branch to a single topic, and each commit too. Write clear commit messages that say what changed and why.
3. Add or update tests where possible, and run the checks below.
4. Open a pull request to `main` and describe how you tested the change.

GitHub builds and tests every pull request on Windows, Linux and macOS, and `main` again after the merge. In every pull request, it also checks the format and runs the inspections of Rider. All checks must succeed.

Pull requests are merged with a merge commit, never squashed or rebased. This keeps your commits and their signatures as they are, so tidy them up before the merge. If `main` has changed in the meantime and there are conflicts, rebase your branch. Delete the branch after the merge.

## Checks before a pull request

Before you open a pull request, make sure that these commands succeed:

```
dotnet build
dotnet format --verify-no-changes
dotnet test
```

GitHub also checks the code with the inspections of Rider and fails if there are warnings. You can run the same check yourself, which is optional and needs PowerShell 7:

```
pwsh build/Inspect-Code.ps1
```

It uses InspectCode from JetBrains, which is not part of this project. The first run downloads about 200 MB from NuGet, and by using it you accept the [license of JetBrains](https://www.jetbrains.com/legal/docs/resharper/resharper_clt_license/).

### Code coverage

GitHub also measures which code the tests reach, and attaches a readable report to every run:

| Project | Lines | Branches | Below the limit |
| --- | --- | --- | --- |
| Library (`Core`) | 95 % | 90 % | The check fails |
| Command line program (`Cli`) | 85 % | 80 % | Warning |
| Desktop app (`App`) | 85 % | 80 % | Warning |

The limit of the library does not include `HidChargerDevice` and `HidChargerTransport`, because they need a real charger. You can run the same check yourself with PowerShell 7. The report is then in `artifacts/coverage/report`:

```
pwsh build/Check-Coverage.ps1
```

### Mutation testing

Reaching a line does not mean that a test would notice a mistake in it. Once a week, [Stryker](https://stryker-mutator.io) therefore changes the code of the library in many small ways, for example `>` to `>=`, and checks whether a test fails. If the tests notice less than 95 % of the changes, there is a warning. Below 90 %, the run fails. This never affects pull requests. The maintainer can also start the workflow "Mutation testing" by hand. Its summary lists every change that no test noticed.

Not all of them need a new test. Some changes make no difference, and others only affect details that are not worth a test. The simulated charger, the USB classes and changed texts are left out, see `stryker-config.json` in the tests of the library.

## Code style

The rules for code and tests are in [docs/coding-style.md](docs/coding-style.md). Please read them before you write code.

## Signed commits

All commits must be signed and show as "Verified" on GitHub, also those in pull requests. Otherwise, the pull request cannot be merged. GPG, SSH and S/MIME signatures are all fine. See GitHub's guide on [signing commits](https://docs.github.com/en/authentication/managing-commit-signature-verification/signing-commits).

If you forgot it, `git rebase --force-rebase --gpg-sign origin/main` signs all commits of your branch. Push it with `git push --force-with-lease` afterwards.

## Dependencies

The license of a new package must be compatible with MIT. If the package becomes part of the released program, add its license text to the `licenses` folder, which is included in every release. `app` and `cli` hold the texts for one program, `shared` those for both.

Once a week, [Dependabot](https://docs.github.com/en/code-security/dependabot) looks for updates and opens up to three pull requests: one for the NuGet packages and tools, one for the actions in the workflows, and one for HidSharp. Before the maintainer merges one of them:

- All checks must succeed, as for every other pull request.
- If a package is part of the released program, its license texts in `licenses` must still be up to date.
- An update of HidSharp must be tested with a real charger, because the automated tests cannot check the USB connection.

Dependabot does not update the .NET SDK in `global.json` and the version of Stryker in `.github/workflows/mutation.yml`. The maintainer changes them by hand.

## Versions and releases

The version comes from the latest Git tag and is set by [MinVer](https://github.com/adamralph/minver) while building. It is not written down anywhere else. Commits after a tag get a version like `0.1.1-alpha.0.5`, which is five commits after `v0.1.0`. MinVer needs the history for this, so do not use a shallow clone.

Only the maintainer creates releases:

1. If the packages or their contents have changed, start the workflow `Package` by hand on GitHub. It checks the code, and builds and starts the programs on Windows, Linux and macOS without creating a release. For Windows and Linux with ARM processors, this is the only check before the tag, because pull requests are not tested there.
2. Create a signed tag on a commit of `main` and push it. Versions with a suffix, such as `v0.2.0-beta.1`, become pre-releases.

   ```
   git tag -s v0.1.0 -m "v0.1.0"
   git push origin v0.1.0
   ```

3. GitHub checks the signature of the tag and the format and inspections of the code, runs the tests on Windows and Linux (x64 and ARM64) and on macOS, builds the packages of the app and of the command line program on each of them, records [where they were built](README.md#check-where-a-package-was-built) and creates a draft of the release with the checksums in `SHA256SUMS`. The names of the Windows packages end with `-unsigned`.
4. Create the signed Windows packages. Download `SHA256SUMS` and the four `-unsigned` packages from the draft and connect SimplySign Desktop, which makes the certificate from Certum available to Windows. The first command shows its thumbprint, which the second one needs:

   ```
   Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert
   pwsh build/Sign-WindowsPackages.ps1 -DownloadFolder <folder> -Thumbprint <thumbprint>
   ```

   The script checks the downloads, signs the programs, starts those for x64 once, and creates the four signed packages and the new `SHA256SUMS` in `artifacts/signed`. Add the packages to the draft and replace `SHA256SUMS` there. Keep the `-unsigned` packages, because GitHub's record of where they were built only fits them. The script uses `signtool.exe` from the Windows SDK, for example from the Chocolatey package `windows-sdk-11-version-22h2-all`.

5. Sign the new `SHA256SUMS` from `artifacts/signed` with GPG. The private key stays on your own device and must never be stored on GitHub.

   ```
   gpg --armor --detach-sign SHA256SUMS
   ```

6. Add `SHA256SUMS.asc` to the draft, complete the notes and publish the release. Afterwards, its files can no longer be changed.

Usually, only the latest version gets fixes. If an older one needs a fix after all, for example 0.1 while `main` is already at 0.2:

1. Fix the problem on `main` first, with a pull request as usual.
2. Create the branch `release/0.1` from the last tag of this version, unless it exists already.
3. Copy the fix with `git cherry-pick -x --gpg-sign <commit>` to a branch of its own, and open a pull request to `release/0.1`.
4. Create the tag, for example `v0.1.1`, on `release/0.1`. Do not mark this release as the latest one.

How users check a download is described in the [README](README.md#check-a-download). If the signing key changes, update the fingerprint there.

## Use of AI

AI tools are welcome, as long as their use is transparent:

- Name the AI tool in a `Co-Authored-By` line in every commit it helped to create.
- Read, understand and test everything before you submit it. You are responsible for your contribution, not the tool.

## Charging safety

Wrong charging values can damage batteries and cause fires. Changes that affect charging values, limits or commands sent to the charger must:

- validate every value against the limits for the battery type before it is sent
- include tests for those limits
- state in the pull request whether the change was tested on a real charger, and with which firmware version

Firmware updates are out of scope. Please do not add commands that write firmware to the charger.

## License

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
