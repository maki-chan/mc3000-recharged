# Contributing to MC3000 Recharged

Thanks for your interest in improving MC3000 Recharged, an unofficial, open-source app for the SkyRC MC3000 battery charger. This project is not affiliated with SkyRC.

## Reporting bugs

Search the existing issues first. If your problem is new, open an issue with steps to reproduce it, what you expected and what happened instead. Please include:

- the app version or commit
- your operating system and its version
- the charger's firmware version
- the battery type (for example LiIon, NiMH or LTO) and the charging mode

## Suggesting features

Open an issue and discuss the idea before you write code. This avoids work on changes that do not fit the project. Small fixes can go straight to a pull request.

## Pull requests

- Keep each pull request to a single topic.
- Write clear commit messages that say what changed and why.
- Add or update tests where possible, and make sure `dotnet test` passes.
- Describe how you tested the change.

GitHub builds and tests every push and pull request on Windows and Linux. macOS is only tested for releases, because it is expensive while the repository is private.

## Code style

Most rules are set up in `.editorconfig`, and warnings are errors. Before you open a pull request, make sure that these commands succeed:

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

The tests check the names of the tests, and the names and order of the regions. Some other rules cannot be checked automatically, so please read them once. Rider shows some of them as suggestions.

### Notation

- Use `var` wherever it is possible, also for built-in types and in loops. `var` must not change the type, so write `var sign = 1.0;` or add a cast if you need something else than the type of the value.
- Use keywords instead of class names: `string`, not `String`.
- Use `_camelCase` for private fields, `PascalCase` for constants, `I…` for interfaces, and `…Async` for asynchronous methods. Constants inside a method are `camelCase` like other local variables.
- Always use braces, each on its own line.
- Use the short form with `=>` only for members that fit on one line. Everything else gets a block body.
- Indent with 4 spaces, never with tabs. 140 characters per line are a guideline, which is not enforced.

### Structure

- One type per file, named after the type. The only exception is a class with extensions for exactly the type declared in the same file. All other extension classes belong in an `Extensions` folder and namespace.
- Each extension class extends a single type and is named after it. Use extension members where it makes sense.
- Enums belong in an `Enums` folder and namespace, exceptions in `Exceptions`.
- Use file-scoped namespaces that match the folders. `using` directives come first in the file, `System` before all others, then in alphabetical order.
- Group the members of a type into regions with exactly these names, in this order: `Constants`, `Fields`, `Events`, `Properties`, `Constructors`, `Public Methods`, `Internal Methods`, `Protected Methods`, `Private Methods`. Inside the other regions, use the same order from open to closed: public, internal, protected, private.
- Use regions in every type with members, even if there are only a few, but leave out empty ones. Enums have no regions. In a class with extension members, the regions are inside the `extension` block.
- Interface methods and explicit interface implementations belong in `Public Methods`, `protected internal` in `Internal Methods`, `private protected` in `Protected Methods`, and indexers in `Properties`.
- Put one blank line between two regions, after `#region` and before `#endregion`, but none next to the braces of the type.
- Make types `sealed` if possible.
- Keep everything as closed as possible. Start with `private` and open a member only as far as needed: `private protected` or `protected`, then `internal`, then `public`. Types are `internal`, unless another project needs them. What only the tests need is `internal` too.
- Use primary constructors for records and simple classes, and normal constructors otherwise.

```csharp
internal sealed class RetryCounter
{
    #region Constants

    private const int MaximumRetries = 3;

    #endregion

    #region Fields

    private int _retries;

    #endregion

    #region Internal Methods

    internal bool TryNext()
    {
        _retries++;

        return _retries <= MaximumRetries;
    }

    #endregion
}
```

### Safety and quality

- Nullable reference types are enabled everywhere. Avoid the null-forgiving operator `!`. If there is no other way, explain it in a comment.
- Give every magic number a name, especially byte positions, lengths, commands and conversion factors. 0 and 1 may stay if their meaning is obvious, and so may test data that is explained by the name of the test.
- Pass on every `CancellationToken`. Never block on a task with `.Result` or `.Wait()`.

### Blank lines and comments

- Put a blank line before `if`, `for`, `foreach`, `while`, `do`, `switch`, `try`, `lock`, `return`, `break`, `continue` and `throw`, but not directly after an opening brace or a `case` label.
- Put a blank line before a comment, except directly after an opening brace. A comment belongs directly above the code that it explains.
- Do not write comments at the end of a line, and avoid them in the middle of a statement.
- Write code and comments in English. Comments explain why something is done, not what.
- Public types of the library need XML documentation.

```csharp
public int CountRunningSlots(IReadOnlyList<LiveData> slots)
{
    var count = 0;

    foreach (var slot in slots)
    {
        // Unknown states count as running, so that nothing is written to such a slot.
        if (slot.Status.IsWorking)
        {
            count++;
        }
    }

    return count;
}
```

### Tests

Name tests `Method_Situation_Result`, for example `ParseLive_WrongChecksum_ThrowsProtocolException`. Each of the three parts starts with a capital letter or a digit. Asynchronous test methods do not need the suffix `Async`.

Build tests in the order arrange, act, assert. Put exactly one blank line between these blocks and avoid others inside them, except where the rules above require one. Do not add comments such as `// Arrange`. The act block should be a single statement that keeps its result in a variable. Leave out arrange if there is nothing to prepare. If the steps of a test build on each other, it may check something in between.

Write all checks with [AwesomeAssertions](https://awesomeassertions.org). `Assert` from xUnit is not available, so using it breaks the build. FluentAssertions is not an option, because its license restricts commercial use since version 8.

- Use `ThrowExactly` or `ThrowExactlyAsync` for exceptions, and always await the latter.
- Use `Equal` to compare collections and bytes, because `BeEquivalentTo` ignores the order.
- Write `(data?.Slot).Should()`, not `data?.Slot.Should()`. The latter checks nothing if `data` is `null`.

```csharp
[Fact]
public async Task ReadLiveAsync_EmptySlot_ReportsStandby()
{
    await using var client = await Mc3000Client.ConnectAsync(new SimulatedCharger());

    var data = await client.ReadLiveAsync(0);

    data.Status.Should().Be(SlotStatus.Standby);
}

[Fact]
public void ReadLive_InvalidSlot_Throws()
{
    var act = () => PacketBuilder.ReadLive(4);

    act.Should().ThrowExactly<ArgumentOutOfRangeException>();
}
```

## Signed commits

All commits must be signed and show as "Verified" on GitHub. GPG, SSH and S/MIME signatures are all fine. See GitHub's guide on [signing commits](https://docs.github.com/en/authentication/managing-commit-signature-verification/signing-commits).

## Dependencies

The license of a new package must be compatible with MIT. If the package becomes part of the released program, add its license text to the `licenses` folder, which is included in every release.

## Versions and releases

The version comes from the latest Git tag and is set by [MinVer](https://github.com/adamralph/minver) while building. It is not written down anywhere else. Commits after a tag get a version like `0.1.1-alpha.0.5`, which is five commits after `v0.1.0`. MinVer needs the history for this, so do not use a shallow clone.

Only the maintainer creates releases:

1. Create a signed tag on a commit of `main` and push it. Versions with a suffix, such as `v0.2.0-beta.1`, become pre-releases.

   ```
   git tag -s v0.1.0 -m "v0.1.0"
   git push origin v0.1.0
   ```

2. GitHub checks the signature of the tag, runs the tests on Windows, Linux and macOS, builds a package on each of them and creates a draft of the release with the checksums in `SHA256SUMS`.
3. Download `SHA256SUMS` from the draft and sign it. The private key stays on your own device and must never be stored on GitHub.

   ```
   gpg --armor --detach-sign SHA256SUMS
   ```

4. Add `SHA256SUMS.asc` to the draft, check the notes and publish the release.

To check a download, run `gpg --verify SHA256SUMS.asc SHA256SUMS` and compare the checksum of the package with the one in `SHA256SUMS`.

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
