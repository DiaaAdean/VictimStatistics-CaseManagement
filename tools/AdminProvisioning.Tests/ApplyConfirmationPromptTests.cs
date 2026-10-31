using VictimStatistics.AdminProvisioning;
using VictimStatistics.Data;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class ApplyConfirmationPromptTests
{
    private static readonly SqlConnectionTarget DatabaseTarget = ParseDatabaseTarget();

    [Fact]
    public void Confirm_rejects_redirected_input()
    {
        var console = new FakeConsole { IsInputRedirected = true, Response = "GRANT ADMIN ABCD1234" };

        var result = ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.NonInteractive, result);
        Assert.Equal(0, console.ReadCount);
    }

    [Fact]
    public void Confirm_rejects_redirected_output()
    {
        var console = new FakeConsole { IsOutputRedirected = true, Response = "GRANT ADMIN ABCD1234" };

        var result = ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.NonInteractive, result);
        Assert.Equal(0, console.ReadCount);
    }

    [Fact]
    public void Confirm_rejects_redirected_error_output()
    {
        var console = new FakeConsole { IsErrorRedirected = true, Response = "GRANT ADMIN ABCD1234" };

        var result = ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.NonInteractive, result);
        Assert.Equal(0, console.ReadCount);
    }

    [Fact]
    public void Confirm_rejects_missing_input()
    {
        var result = ApplyConfirmationPrompt.Confirm(new FakeConsole(), "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.InputUnavailable, result);
    }

    [Fact]
    public void Confirm_rejects_incorrect_phrase()
    {
        var console = new FakeConsole { Response = "GRANT ADMIN" };

        var result = ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.Incorrect, result);
    }

    [Fact]
    public void Confirm_accepts_exact_phrase_on_console_marked_interactive()
    {
        var console = new FakeConsole { Response = "GRANT ADMIN ABCD1234" };

        var result = ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        Assert.Equal(ApplyConfirmationStatus.Confirmed, result);
    }

    [Fact]
    public void Confirm_displays_only_masked_target_identity()
    {
        var console = new FakeConsole { Response = "GRANT ADMIN ABCD1234" };

        ApplyConfirmationPrompt.Confirm(console, "a***@example.test", DatabaseTarget, "GRANT ADMIN ABCD1234");

        var output = string.Join(Environment.NewLine, console.Output);
        Assert.Contains("a***@example.test", output);
        Assert.DoesNotContain("alice@example.test", output);
        Assert.DoesNotContain("full-user-id", output);
        Assert.Contains(DatabaseTarget.DisplayName, output);
    }

    private static SqlConnectionTarget ParseDatabaseTarget()
    {
        var parsed = SqlConnectionTargetParser.TryParse(
            "Server=synthetic-sql;Database=synthetic-db",
            out var target,
            out _);
        if (!parsed || target is null)
        {
            throw new InvalidOperationException("Synthetic test target was invalid.");
        }

        return target;
    }

    private sealed class FakeConsole : IProvisioningConsole
    {
        public bool IsInputRedirected { get; init; }
        public bool IsOutputRedirected { get; init; }
        public bool IsErrorRedirected { get; init; }
        public string? Response { get; init; }
        public int ReadCount { get; private set; }
        public List<string> Output { get; } = [];

        public void WriteLine(string value) => Output.Add(value);
        public void Write(string value) => Output.Add(value);

        public string? ReadLine()
        {
            ReadCount++;
            return Response;
        }
    }
}
