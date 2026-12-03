using System.Text;

namespace NileSpice.Domain.Restaurant;

/// <summary>A number guests call. Landlines and short numbers such as 19019 are fine, and it is shown the way it was typed.</summary>
public static class PhoneLine
{
    public const int MaxLength = 40;
    private const string Egypt = "+20";
    private const string Separators = " -(). ";

    /// <summary>The number a phone dials, such as +20237022421. Null when it isn't a phone number.</summary>
    public static string? Dial(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var digits = new StringBuilder();
        var international = false;
        foreach (var c in text)
        {
            if (c is '+' && digits.Length == 0 && !international) international = true;
            else if (char.IsAsciiDigit(c)) digits.Append(c);
            else if (c is >= '٠' and <= '٩') digits.Append((char)('0' + (c - '٠')));
            else if (!Separators.Contains(c)) return null;
        }

        var number = digits.ToString();
        if (!international && number.StartsWith("00"))
        {
            international = true;
            number = number[2..];
        }

        if (international) return number.Length is >= 8 and <= 15 ? "+" + number : null;
        if (number.StartsWith('0')) return number.Length is >= 9 and <= 11 ? Egypt + number[1..] : null;
        return number.Length is >= 3 and <= 8 ? number : null;
    }
}
