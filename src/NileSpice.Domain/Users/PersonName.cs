namespace NileSpice.Domain.Users;

public static class PersonName
{
    // First names that are two words, such as "Abd Elrahman" or "عبد الرحمن". The first word alone isn't a name.
    private static readonly string[] Openings = ["عبد", "أبو", "ابو", "Abd", "Abdel", "Abdul", "Abdal", "Abu", "Abo"];
    private static readonly string[] Articles = ["El", "Al", "Ul"];

    public static string First(string fullName)
    {
        var words = fullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var count = 1;
        if (words.Length > 1 && IsOneOf(Openings, words[0]))
        {
            count = words.Length > 2 && IsOneOf(Articles, words[1]) ? 3 : 2;
        }

        return string.Join(' ', words.Take(count));
    }

    private static bool IsOneOf(string[] known, string word) => known.Contains(word, StringComparer.OrdinalIgnoreCase);
}
