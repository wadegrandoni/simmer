namespace Simmer.Core.Simulation;

/// <summary>
/// Represents a bib number, which can be either a numeric bib (1, 2, 3...)
/// or a forerunner bib (FA, FB, FC).
/// </summary>
public readonly record struct Bib : IComparable<Bib>
{
    public string Value { get; }

    /// <summary>
    /// Whether this is a forerunner bib (FA, FB, or FC).
    /// </summary>
    public bool IsForerunner => Value.Length == 2 &&
        Value[0] == 'F' &&
        Value[1] >= 'A' && Value[1] <= 'C';

    /// <summary>
    /// The value to use for announcements. Numbers are spoken digit-by-digit
    /// (e.g., "42" → "four two", "10" → "one zero") for clarity and consistency.
    /// Forerunners use "F one", "F two", etc. (Kokoro spells "eff" out as E-F-F.)
    /// </summary>
    public string AnnouncementValue => IsForerunner
        ? $"F {DigitToWord(Value[1] - 'A' + 1)}"
        : ConvertToDigitWords(Value);

    /// <summary>
    /// The value to display in the UI. Forerunners show as F1, F2, F3 instead of FA, FB, FC.
    /// </summary>
    public string DisplayValue => IsForerunner
        ? $"F{Value[1] - 'A' + 1}"
        : Value;

    private static string ConvertToDigitWords(string value)
    {
        // Only convert if all characters are digits
        if (!value.All(char.IsDigit))
            return value;

        // Convert each digit to its word form: "42" → "four two", "10" → "one zero"
        return string.Join(" ", value.Select(c => DigitToWord(c - '0')));
    }

    private static string DigitToWord(int n) => n switch
    {
        0 => "zero",
        1 => "one",
        2 => "two",
        3 => "three",
        4 => "four",
        5 => "five",
        6 => "six",
        7 => "seven",
        8 => "eight",
        9 => "nine",
        _ => n.ToString()
    };

    public Bib(string value)
    {
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    public Bib(int value)
    {
        Value = value.ToString();
    }

    public static implicit operator Bib(int value) => new(value);
    public static implicit operator Bib(string value) => new(value);

    /// <summary>
    /// Forerunners sort before regular bibs: FA &lt; FB &lt; FC &lt; 1 &lt; 2 &lt; 3
    /// </summary>
    public int CompareTo(Bib other)
    {
        // Both forerunners: compare by letter (A < B < C)
        if (IsForerunner && other.IsForerunner)
        {
            return Value[1].CompareTo(other.Value[1]);
        }

        // Forerunners come before regular bibs
        if (IsForerunner) return -1;
        if (other.IsForerunner) return 1;

        // Both numeric: compare as integers
        if (int.TryParse(Value, out var thisNum) && int.TryParse(other.Value, out var otherNum))
        {
            return thisNum.CompareTo(otherNum);
        }

        // Fallback to string comparison
        return string.Compare(Value, other.Value, StringComparison.Ordinal);
    }

    public override string ToString() => Value;

    /// <summary>
    /// Creates a forerunner bib (FA, FB, or FC).
    /// </summary>
    /// <param name="index">0-based index (0=FA, 1=FB, 2=FC)</param>
    public static Bib Forerunner(int index)
    {
        if (index < 0 || index > 2)
            throw new ArgumentOutOfRangeException(nameof(index), "Forerunner index must be 0, 1, or 2");

        return new Bib($"F{(char)('A' + index)}");
    }

    /// <summary>
    /// Converts a bib string to internal format (FA, FB, FC).
    /// Handles both display format (F1, F2, F3) and internal format.
    /// </summary>
    public static string ToInternalFormat(string bib)
    {
        if (bib.Length == 2 && bib[0] == 'F' && bib[1] >= '1' && bib[1] <= '3')
        {
            return $"F{(char)('A' + bib[1] - '1')}";  // F1 -> FA
        }
        return bib;
    }

    /// <summary>
    /// Converts a bib string to display format (F1, F2, F3).
    /// Handles both internal format (FA, FB, FC) and display format.
    /// </summary>
    public static string ToDisplayFormat(string bib)
    {
        if (bib.Length == 2 && bib[0] == 'F' && bib[1] >= 'A' && bib[1] <= 'C')
        {
            return $"F{bib[1] - 'A' + 1}";  // FA -> F1
        }
        return bib;
    }
}
