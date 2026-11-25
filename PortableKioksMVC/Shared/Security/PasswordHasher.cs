using System.Security.Cryptography;

namespace PortableKiosk.Shared.Security;

public static class PasswordHasher
{
    public static void Create(string password, int iterations, out byte[] salt, out byte[] hash)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);
        salt = RandomNumberGenerator.GetBytes(16);
        hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
    }

    public static bool Verify(string password, byte[]? salt, byte[]? expectedHash, int iterations)
    {
        if (string.IsNullOrEmpty(password) || salt is not { Length: 16 } ||
            expectedHash is not { Length: 32 } || iterations <= 0)
            return false;

        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, expectedHash);
    }
}
