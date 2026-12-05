using System.Text;

namespace NileSpice.Domain.Users;

/// <summary>Every number is kept in one form, such as +201012345678, however it was typed.</summary>
public static class PhoneNumber
{
    /// <summary>A + and at most 15 digits.</summary>
    public const int MaxLength = 16;

    private const string Egypt = "20";
    private const string Separators = " -().\u00A0";

    /// <summary>Null when it isn't a mobile number from Egypt, or a number from another country that starts with +.</summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var digits = new StringBuilder();
        var international = false;
        foreach (var c in text)
        {
            if (c is '+' && digits.Length == 0 && !international) international = true;
            else if (char.IsAsciiDigit(c)) digits.Append(c);
            else if (c is >= '\u0660' and <= '\u0669') digits.Append((char)('0' + (c - '\u0660')));
            else if (c is >= '\u06F0' and <= '\u06F9') digits.Append((char)('0' + (c - '\u06F0')));
            else if (!Separators.Contains(c) && !IsInvisible(c)) return null;
        }

        var number = digits.ToString();
        if (!international && number.StartsWith("00"))
        {
            international = true;
            number = number[2..];
        }

        if (international && !number.StartsWith(Egypt)) return IsForeign(number) ? "+" + number : null;

        if (number.StartsWith(Egypt) && number.Length > 11) number = number[Egypt.Length..];
        else if (international) return null;

        var local = number.TrimStart('0');
        return number.Length - local.Length <= 1 && IsEgyptianMobile(local) ? $"+{Egypt}{local}" : null;
    }

    public static bool IsValid(string? text) => Normalize(text) is not null;

    /// <summary>Adds spaces, so people can read it.</summary>
    public static string Format(string number) =>
        number.Length == 13 && number.StartsWith("+" + Egypt) ? $"+{Egypt} {number[3..5]} {number[5..9]} {number[9..]}" : number;

    // Country code 1 always has ten digits after it. Checking that catches Egyptian numbers typed with one zero too many.
    private static bool IsForeign(string number) =>
        number.Length is >= 8 and <= 15 && number[0] != '0' && (number[0] != '1' || number.Length == 11);

    private static bool IsEgyptianMobile(string number) => number.Length == 10 && number[0] == '1' && "0125".Contains(number[1]);

    // Phones often copy a number with these around it, to keep it left to right.
    private static bool IsInvisible(char c) => c is '\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');
}
