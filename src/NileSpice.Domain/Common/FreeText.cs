namespace NileSpice.Domain.Common;

/// <summary>Something people typed in their own words, such as a comment or a note for the restaurant.</summary>
public static class FreeText
{
    /// <summary>Trims each line and keeps at most one empty line in a row. Null when nothing is left.</summary>
    public static string? Clean(string? text)
    {
        // Browsers send two characters for a new line. Long gaps between lines would push other things away.
        var lines = (text ?? "").ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim());
        var clean = string.Join('\n', lines).Trim();
        while (clean.Contains("\n\n\n")) clean = clean.Replace("\n\n\n", "\n\n");
        return clean.Length == 0 ? null : clean;
    }
}
