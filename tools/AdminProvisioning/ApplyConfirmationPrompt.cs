using VictimStatistics.Data;

namespace VictimStatistics.AdminProvisioning;

public interface IProvisioningConsole
{
    bool IsInputRedirected { get; }
    bool IsOutputRedirected { get; }
    bool IsErrorRedirected { get; }
    void WriteLine(string value);
    void Write(string value);
    string? ReadLine();
}

public enum ApplyConfirmationStatus
{
    Confirmed,
    NonInteractive,
    InputUnavailable,
    Incorrect
}

public static class ApplyConfirmationPrompt
{
    public static bool IsInteractive(IProvisioningConsole console) =>
        !console.IsInputRedirected
        && !console.IsOutputRedirected
        && !console.IsErrorRedirected;

    public static ApplyConfirmationStatus Confirm(
        IProvisioningConsole console,
        string maskedEmail,
        SqlConnectionTarget databaseTarget,
        string confirmationPhrase)
    {
        if (!IsInteractive(console))
        {
            return ApplyConfirmationStatus.NonInteractive;
        }

        console.WriteLine($"Target account: {maskedEmail}");
        console.WriteLine($"Database target: {databaseTarget.DisplayName}");
        console.Write($"Type \"{confirmationPhrase}\" to continue: ");

        string? response;
        try
        {
            response = console.ReadLine();
        }
        catch (IOException)
        {
            return ApplyConfirmationStatus.InputUnavailable;
        }

        if (response is null)
        {
            return ApplyConfirmationStatus.InputUnavailable;
        }

        return string.Equals(response, confirmationPhrase, StringComparison.Ordinal)
            ? ApplyConfirmationStatus.Confirmed
            : ApplyConfirmationStatus.Incorrect;
    }
}
