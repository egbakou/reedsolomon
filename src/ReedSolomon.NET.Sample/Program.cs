using ReedSolomon.NET.Sample.Commands;
using Spectre.Console.Cli;

// Sample CLI for ReedSolomon.NET, built on Spectre.Console.Cli.
//
//   dotnet run --project src/ReedSolomon.NET.Sample -c Release -- <command> [args]
//
// Run with --help (or no command) to see the command list.

var app = new CommandApp();
app.Configure(config =>
{
    config.SetApplicationName("reedsolomon-sample");

    config
        .AddCommand<InMemoryCommand>("inmemory")
        .WithDescription("In-memory array API demo: Split/Encode/Reconstruct/Verify/Join + Update.")
        .WithExample("inmemory");

    config
        .AddCommand<EncodeCommand>("encode")
        .WithDescription("Encode a file into K+M shard files.")
        .WithExample("encode", "-s", "input.bin", "-d", "./shards")
        .WithExample("encode", "-s", "input.bin", "-d", "./shards", "-k", "10", "-m", "4");

    config
        .AddCommand<DecodeCommand>("decode")
        .WithDescription("Restore a file from its shards, also with lost or corrupt parts.")
        .WithExample("decode", "-d", "./shards", "-o", "recovered.bin");

    config
        .AddCommand<VerifyCommand>("verify")
        .WithDescription("Check every chunk against its SHA-256, and the parity against the data.")
        .WithExample("verify", "-d", "./shards");

    config
        .AddCommand<RepairCommand>("repair")
        .WithDescription("Rebuild the missing and corrupt shards of a set in place.")
        .WithExample("repair", "-d", "./shards");

    config
        .AddCommand<StreamingCommand>("streaming")
        .WithDescription("Streaming self-test on your file: encode, drop random shards, recover, compare SHA-256.")
        .WithExample("streaming", "-s", "input.bin");

    config
        .AddCommand<DemoCommand>("demo")
        .WithDescription("Generate a random file, then run the streaming self-test on it.")
        .WithExample("demo", "64")
        .WithExample("demo", "64", "-k", "17", "-m", "3");

    config
        .AddCommand<RemoteCommand>("remote")
        .WithDescription("Download a file from a URL (Downloader), then run the streaming self-test on it.")
        .WithExample("remote")
        .WithExample("remote", "-u", "https://proof.ovh.net/files/10Mb.dat")
        .WithExample("remote", "-u", "https://ash-speed.hetzner.com/100MB.bin");
});

// Ctrl+C cancels the command instead of ending the process, so that it can
// delete its temporary files.
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

return await app.RunAsync(args, cancellation.Token);
