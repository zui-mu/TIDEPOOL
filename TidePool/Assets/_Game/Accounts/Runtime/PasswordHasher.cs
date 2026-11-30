using System;
using System.Globalization;
using System.Security.Cryptography;

namespace TidePool.Accounts
{
    internal static class PasswordHasher
    {
        private const string Scheme = "pbkdf2-sha256";
        private const int Iterations = 600000;
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const string MissingUserHash =
            "pbkdf2-sha256$600000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

        internal static string Hash(string password)
        {
            byte[] salt = new byte[SaltSize];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(salt);

            return Scheme + "$" + Iterations.ToString(CultureInfo.InvariantCulture) + "$" +
                Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(Derive(password, salt));
        }

        internal static bool Verify(string password, string storedHash)
        {
            bool userExists = storedHash != null;
            var parts = (storedHash ?? MissingUserHash).Split('$');
            if (parts.Length != 4 || parts[0] != Scheme ||
                parts[1] != Iterations.ToString(CultureInfo.InvariantCulture))
                return false;

            try
            {
                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                if (salt.Length != SaltSize || expected.Length != HashSize)
                    return false;

                return CryptographicOperations.FixedTimeEquals(Derive(password, salt), expected) && userExists;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static byte[] Derive(string password, byte[] salt)
        {
            using var algorithm = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
            return algorithm.GetBytes(HashSize);
        }
    }
}
