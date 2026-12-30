# ReedSolomon.NET

A Reed-Solomon erasure-coding library for .NET 10 and later. The goals, in
order: correct bytes, best possible throughput, and an API small enough to learn
from the README. When two designs perform the same, choose the one with less code.

## Compatibility

- Parity bytes must not change for a given input. Users have shards on disk that
  were written by older versions, so the matrix construction and the field
  polynomial are a storage format, not an implementation detail. The output also
  matches the default matrix of klauspost/reedsolomon.
- Streaming encode trims the final chunk instead of padding it. Older shard sets
  are padded, and decode has to keep accepting them.
- `tests/ReedSolomon.NET.Tests/PublicApi/ReedSolomon.NET.approved.txt` is the
  public API contract. Show the diff and get approval before updating it, because
  every public member is one we have to support.

## Buffers and concurrency

- One codec instance is shared by many threads, so keep per-call state out of it.
- Callers own their streams and buffers. Do not dispose or retain them.
- Await every in-flight read or write, including after a failure, before
  returning its buffer to the pool. Otherwise the I/O writes into memory that
  another caller has already rented.
- Clear pooled buffers that held shard data or references when returning them,
  because the shared pool hands them to unrelated code.
- `DecodeAsync` must fail on truncated input rather than write a short file.

## Performance

- The serial paths of `Encode`, `Verify`, and `Update` allocate nothing, and tests
  enforce it. Keep `Parallel.For` lambdas in separate methods: a lambda in the
  same method allocates its closure even when the serial branch runs.
- Measure before and after on the same machine, with nothing else running, and
  report the CPU and runtime. A plausible kernel can be slower: check the numbers
  before keeping it.
- Avoid `IterationSetup` in BenchmarkDotNet microbenchmarks. It forces one
  invocation per iteration and distorts short operations.
- CI on GitHub tests AVX2, SSSE3, ARM NEON, and scalar code on Linux. It does not cover
  GFNI, AVX-512, or Windows, so a change there needs a test run on such a machine.

## Commands

```bash
dotnet build ReedSolomon.slnx -c Release --warnaserror
dotnet test --project tests/ReedSolomon.NET.Tests/ReedSolomon.NET.Tests.csproj -c Release --no-build
dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release -- --job short --filter "*EncodeBenchmarks*"
```

On x64, the CPU's best path runs. These settings select a lower one:
`DOTNET_EnableAVX512=0` for GFNI alone, `DOTNET_EnableGFNI=0` for AVX2,
`DOTNET_EnableAVX2=0` for SSSE3, and also `DOTNET_EnableHWIntrinsic=0` for scalar.

`global.json` selects the .NET 10 SDK. Settings that every project shares go into
`Directory.Build.props`, and package versions into `Directory.Packages.props`, so a
`PackageReference` has no version.

While working, run the tests for what changed. Run the full suite once at the end.

## Style

- Write source, comments, and docs in ASCII, with `x` for multiplication and no
  em dashes.
- Code should be explicit and speak for itself. Variables, parameters, constants,
  and methods all get names that say what they hold or do: `firstOutput`, not
  `first`, `processedBytes`, not `done`, and `Multiply`, not `Run`. Use `i` only for
  a plain loop counter, and leave out abbreviations.
- Use `?:` only for a short choice between two values. Use `if` with braces when a branch
  throws, awaits, or needs its own calculation, and a `switch` expression for three or
  more cases.
- Do not pass a long or nested call as an argument. Put its result in a variable
  with a meaningful name first.
- Name an argument whose value does not explain itself, such as a number, `true`, or
  `null`, and the arguments of calls with many parameters.
- When a call does not fit well on one line, put one argument on each line:

  ```csharp
  var codec = new ReedSolomonCodec(
      dataShards: 10,
      parityShards: 4,
      new ReedSolomonOptions { MaxDegreeOfParallelism = 1 });
  ```

  Lines that form a table, such as benchmark scenarios, may keep one entry per line.
- Do not chain two or more calls on one line. Put each call on its own line. Only a type
  name keeps its first call, as in `Enumerable.Range(0, count)`:

  ```csharp
  await pipeline
      .RunAsync(ReadChunkAsync, WriteDataAsync)
      .ConfigureAwait(false);
  ```

  When the chain is inside an argument or a condition, put its result in a variable first.
- In a method with an expression body, always put `=>` at the start of a new line, also when
  the method would fit on one line. Properties may stay on one line:

  ```csharp
  private static int DivideRoundingUp(int value, int divisor)
      => (value - 1) / divisor + 1;
  ```

- Put an empty line between steps that do not belong together, such as argument checks,
  preparing values, the work itself, and moving on to the next item. Keep a value next to
  the line that uses it:

  ```csharp
  ShardValidation.ThrowIfWrongLength(
      shardIndex: i,
      actual: shard.Length,
      expected: shards[0].Length,
      nameof(shards));

  var shardData = shard.AsSpan(0, Math.Min(shard.Length, destination.Length));
  shardData.CopyTo(destination);

  destination = destination[shardData.Length..];
  ```

- Put an empty line before `return` when other code comes before it in the same block.
- Write `if (destination.IsEmpty is false)`, not `if (!destination.IsEmpty)`, because the
  `!` is easy to miss. Do not write `is true`.
- Comments explain a constraint or a reason the code cannot show. Do not repeat the
  code, and leave out section banners and change history. Before removing a comment,
  check that it does not state a rule, a precondition, or a reason.
- Do not comment settings in `.props`, `.csproj`, or `.json` files when their name already
  says what they do.
- Do not use `#pragma warning disable`, `[SuppressMessage]`, or `<NoWarn>`. Fix the warning,
  or turn the rule off in `.editorconfig` for the smallest set of files, with the reason.
- Leave no Rider warnings, in tests and benchmarks too. The build does not report most
  of them, so check for these before finishing:
  - Do not test a value for null when its type says that it cannot be null. Correct the
    type, or keep the information another way, such as a list of the lost shards.
  - In async code, use `await using` for streams.
  - Do not use a disposed variable inside a lambda. Start the task first and pass the
    task to the assertion.
  - Remove unused members, and make a member private when only its own type uses it.
    `Scenarios` and `Shapes` stay public for BenchmarkDotNet and xUnit.
- Prefer a private method to a local function. Where a local function has to capture
  variables, put `return;` before it.
- Give a method that is hard to understand a short summary in simple words.
- Name constants instead of using bare numbers, and keep them private unless other
  code uses them.
- Do not put copyright notices in file headers. `LICENSE` has them.
- Use American spelling: `canceled`, `afterward`, `honor`.
- In benchmark tables, write the unit next to every value.
- Keep the speeds in the docs up to date. `README.md` and the pages in `doc/benchmarks/`
  show the same results for every machine: `Encode`, `Verify`, `Reconstruct`, `Update`, and
  the stream methods. After a change that makes one of them faster or slower, run the
  command in `doc/benchmarks.md` on each machine again, and update both.
- One type per file, in a file named after it. Group files in folders by subject.
- One responsibility per class. Split a class when a second one appears instead of
  letting it grow: `ReedSolomonCodec` only checks arguments and passes the work on.
- When values always travel together, give them a type instead of a long parameter
  list. On paths that must not allocate, make it a struct.
- Add an interface or a pattern when a second implementation exists, not before.
- For a large change, write the plan in a Markdown file and wait for approval.

## Tests

- Put a test in the folder and class of the feature it covers, and shared data,
  streams, and assertions in `Infrastructure/`.
- Each test proves something that no other test proves. Do not test property getters or
  repeat a case with other numbers. Strengthen an existing test, or use one theory.
- A test never returns early without a result. Skip it with a reason, or do not run it
  for that case.

## Releases

- Publishing a release on GitHub pushes the package to nuget.org, where a version can
  never be replaced. Ask before creating one.
