using System.Security.Cryptography;
using System.Text;

namespace Synesthesia_Audio.Core;

/// <summary>
/// PBKDF2-SHA256 hashing for the optional R-18 fallback PIN. Never stores or compares plaintext PINs.
/// </summary>
public static class PinHasher
{
    private const string Prefix = "v1";
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int DefaultIterations = 100_000;
    private const int MinIterations = 10_000;

    public static bool IsValidPin(string? pin) =>
        !string.IsNullOrEmpty(pin) && pin.Length is >= 4 and <= 12 && pin.All(char.IsDigit);

    public static string Hash(string pin, int iterations = DefaultIterations)
    {
        if (!IsValidPin(pin))
            throw new ArgumentException("PIN must be 4 to 12 digits.", nameof(pin));
        if (iterations < MinIterations)
            throw new ArgumentOutOfRangeException(nameof(iterations), $"Iterations must be at least {MinIterations}.");

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin), salt, iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"{Prefix}:{iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string? pin, string? storedHash)
    {
        if (string.IsNullOrEmpty(pin) || string.IsNullOrEmpty(storedHash)) return false;

        var parts = storedHash.Split(':');
        if (parts.Length != 4 || parts[0] != Prefix) return false;
        if (!int.TryParse(parts[1], out var iterations) || iterations < MinIterations) return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length == 0 || expected.Length == 0) return false;

            var actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(pin), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
