# Coding style

These rules apply to all code and tests of MC3000 Recharged. Everything else about contributing is in [CONTRIBUTING.md](../CONTRIBUTING.md).

Most rules are set up in `.editorconfig`, and warnings are errors. The tests check the names of the tests, and the names and order of the regions. Some other rules cannot be checked automatically, so please read them once. Rider shows some of them as suggestions.

## Notation

- Use `var` wherever it is possible, also for built-in types and in loops. `var` must not change the type, so write `var sign = 1.0;` or add a cast if you need something else than the type of the value.
- Use keywords instead of class names: `string`, not `String`.
- Use `_camelCase` for private fields, `PascalCase` for constants, `I…` for interfaces, and `…Async` for asynchronous methods. Constants inside a method are `camelCase` like other local variables.
- Always use braces, each on its own line.
- Use the short form with `=>` only for members that fit on one line. Everything else gets a block body.
- Indent with 4 spaces, never with tabs. 140 characters per line are a guideline, which is not enforced.

## Structure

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

## Safety and quality

- Nullable reference types are enabled everywhere. Avoid the null-forgiving operator `!`. If there is no other way, explain it in a comment.
- Give every magic number a name, especially byte positions, lengths, commands and conversion factors. 0 and 1 may stay if their meaning is obvious, and so may test data that is explained by the name of the test.
- Pass on every `CancellationToken`. Never block on a task with `.Result` or `.Wait()`.

## Blank lines and comments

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

## Tests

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
