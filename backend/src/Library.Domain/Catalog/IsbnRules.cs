namespace Library.Domain.Catalog;

/// <summary>
/// ISBN rules. ISBNs are stored in a canonical form: digits only (plus a trailing 'X' for ISBN-10),
/// no hyphens or spaces. "978-0-441-17271-9" and "9780441172719" therefore refer to the same book,
/// which is what makes the database UNIQUE constraint meaningful.
/// </summary>
public static class IsbnRules
{
    /// <summary>Removes hyphens and whitespace and upper-cases a trailing 'x'.</summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new string(value.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
    }

    /// <summary>True when the value is a valid ISBN-10 or ISBN-13 (including the check digit).</summary>
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var isbn = Normalize(value);
        return isbn.Length switch
        {
            10 => IsValidIsbn10(isbn),
            13 => IsValidIsbn13(isbn),
            _ => false,
        };
    }

    private static bool IsValidIsbn10(string isbn)
    {
        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            int digit;
            if (i == 9 && isbn[i] == 'X')
            {
                digit = 10;
            }
            else if (char.IsAsciiDigit(isbn[i]))
            {
                digit = isbn[i] - '0';
            }
            else
            {
                return false;
            }

            sum += digit * (10 - i);
        }

        return sum % 11 == 0;
    }

    private static bool IsValidIsbn13(string isbn)
    {
        if (!isbn.All(char.IsAsciiDigit))
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            sum += (isbn[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        var check = (10 - (sum % 10)) % 10;
        return check == isbn[12] - '0';
    }
}
