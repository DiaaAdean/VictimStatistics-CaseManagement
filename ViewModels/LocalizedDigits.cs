namespace VictimStatistics.ViewModels;

internal static class LocalizedDigits
{
    public static string? ToAscii(string? value)
    {
        if (value is null)
        {
            return null;
        }

        return string.Create(value.Length, value, static (destination, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                var character = source[index];
                destination[index] = character switch
                {
                    >= '\u0660' and <= '\u0669' => (char)('0' + character - '\u0660'),
                    >= '\u06F0' and <= '\u06F9' => (char)('0' + character - '\u06F0'),
                    _ => character
                };
            }
        });
    }
}
