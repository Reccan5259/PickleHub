using System.Text.RegularExpressions;

namespace PickleHub.Services;

// The same validation rules as the browser (js/app.js).
// The server checks again because browser checks can be skipped.
public static partial class InputRules
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;
    public const int ReasonMinLength = 3;
    public const int ReasonMaxLength = 200;

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^09\d{9}$")]
    private static partial Regex LocalMobilePattern();          // 09171234567

    [GeneratedRegex(@"^\+?639\d{9}$")]
    private static partial Regex InternationalMobilePattern();  // +639171234567 or 639171234567

    [GeneratedRegex(@"^[A-Za-z0-9]{6,20}$")]
    private static partial Regex ReferencePattern();            // GCash / Maya reference number

    public static bool IsValidEmail(string email) =>
        email.Length <= 254 && EmailPattern().IsMatch(email);

    // 8–128 characters, at least one letter and one number.
    public static bool IsStrongPassword(string password) =>
        password.Length >= PasswordMinLength &&
        password.Length <= PasswordMaxLength &&
        password.Any(char.IsAsciiLetter) &&
        password.Any(char.IsAsciiDigit);

    public static string NormalizeEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    // Accepts 09171234567, 0917 123 4567, 0917-123-4567, +639171234567 or 639171234567.
    // Returns the number as 09XXXXXXXXX, or null if it is not a valid Philippine mobile number.
    public static string? NormalizeMobile(string? input)
    {
        string digits = new string((input ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());

        if (LocalMobilePattern().IsMatch(digits))
        {
            return digits;
        }
        if (InternationalMobilePattern().IsMatch(digits))
        {
            return "0" + digits[^10..];   // keep the last 10 digits after "63"
        }
        return null;
    }

    public static bool IsValidReference(string reference) => ReferencePattern().IsMatch(reference);

    // Returns an error message, or null if the reason is fine.
    public static string? CheckReason(string reason)
    {
        if (reason.Length < ReasonMinLength) return "Please enter a reason for cancelling (at least 3 characters).";
        if (reason.Length > ReasonMaxLength) return "The reason must be 200 characters or fewer.";
        return null;
    }
}