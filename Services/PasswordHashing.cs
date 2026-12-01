using System.Security.Cryptography;

namespace PickleHub.Services;

// Turns a password into a one-way hash before it is saved.
// The real password is never stored, so even someone who opens picklehub.db cannot read it.
// Uses PBKDF2 with SHA-256 and a random salt (built into .NET, no extra package needed).
public static class PasswordHashing
{
    private const int SaltSize = 16;      // bytes
    private const int KeySize = 32;       // bytes
    private const int Iterations = 100_000;

    // Result format: "iterations.salt.hash" (salt and hash in Base64).
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string storedHash)
    {
        string[] parts = storedHash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int iterations))
        {
            return false;
        }

        byte[] salt = Convert.FromBase64String(parts[1]);
        byte[] expectedKey = Convert.FromBase64String(parts[2]);
        byte[] actualKey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);

        // Compares in constant time so the check does not leak timing information.
        return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
    }
}