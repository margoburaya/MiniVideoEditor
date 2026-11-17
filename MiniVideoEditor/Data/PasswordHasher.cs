using System;
using System.Security.Cryptography;

namespace MiniVideoEditor.Data
{
    /// <summary>Хранение паролей только в виде хэша: PBKDF2 + случайная соль. Формат: PBKDF2$итерации$соль$хэш.</summary>
    public static class PasswordHasher
    {
        private const int Iterations = 10000;

        public static string Hash(string password)
        {
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            return "PBKDF2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(Derive(password, salt, Iterations));
        }

        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored) || password == null) return false;
            var p = stored.Split('$');
            int iters;
            if (p.Length != 4 || p[0] != "PBKDF2" || !int.TryParse(p[1], out iters)) return false;
            byte[] salt, expected;
            try { salt = Convert.FromBase64String(p[2]); expected = Convert.FromBase64String(p[3]); }
            catch (FormatException) { return false; }
            var actual = Derive(password, salt, iters);
            if (actual.Length != expected.Length) return false;
            int diff = 0;
            for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ expected[i];   // сравнение за постоянное время
            return diff == 0;
        }

        private static byte[] Derive(string password, byte[] salt, int iters)
        {
            using (var d = new Rfc2898DeriveBytes(password, salt, iters)) return d.GetBytes(32);
        }
    }
}
