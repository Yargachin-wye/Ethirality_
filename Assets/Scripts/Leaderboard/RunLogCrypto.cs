using System;
using System.Security.Cryptography;
using System.Text;

namespace Leaderboard
{
    // Seals a chunk body with the server's RSA public key so the log cannot be
    // read from the WAL file or from traffic; only the server (private key) can
    // open it. Byte-compatible with supabase/functions/_shared/logcrypto.ts:
    //   k   = RSA-OAEP(SHA-1) of encKey[32] || macKey[32]
    //   ct  = AES-256-CBC/PKCS7(encKey, iv, utf8(plaintext))
    //   mac = HMAC-SHA256(macKey, iv || ct)
    // The public key is "n:e", both base64url as in a JWK.
    public static class RunLogCrypto
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // With no key configured the body is returned unchanged (dev servers
        // without RUN_LOG_PRIVATE_KEY accept plaintext chunks).
        public static string Seal(string plaintext, string publicKey)
        {
            if (string.IsNullOrEmpty(publicKey)) return plaintext;
            using (var rng = RandomNumberGenerator.Create())
            {
                var cek = new byte[64];
                var iv = new byte[16];
                rng.GetBytes(cek);
                rng.GetBytes(iv);
                var encKey = new byte[32];
                var macKey = new byte[32];
                Buffer.BlockCopy(cek, 0, encKey, 0, 32);
                Buffer.BlockCopy(cek, 32, macKey, 0, 32);

                byte[] ct;
                using (var aes = Aes.Create())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;
                    var plain = Utf8.GetBytes(plaintext);
                    using (var enc = aes.CreateEncryptor())
                        ct = enc.TransformFinalBlock(plain, 0, plain.Length);
                }

                var signed = new byte[iv.Length + ct.Length];
                Buffer.BlockCopy(iv, 0, signed, 0, iv.Length);
                Buffer.BlockCopy(ct, 0, signed, iv.Length, ct.Length);
                byte[] mac;
                using (var hmac = new HMACSHA256(macKey))
                    mac = hmac.ComputeHash(signed);

                byte[] wrapped;
                using (var rsa = RSA.Create())
                {
                    rsa.ImportParameters(ParsePublicKey(publicKey));
                    wrapped = rsa.Encrypt(cek, RSAEncryptionPadding.OaepSHA1);
                }

                return "{\"v\":1,\"k\":\"" + Convert.ToBase64String(wrapped)
                    + "\",\"iv\":\"" + Convert.ToBase64String(iv)
                    + "\",\"ct\":\"" + Convert.ToBase64String(ct)
                    + "\",\"mac\":\"" + Convert.ToBase64String(mac) + "\"}";
            }
        }

        public static RSAParameters ParsePublicKey(string publicKey)
        {
            var parts = publicKey.Split(':');
            if (parts.Length != 2)
                throw new ArgumentException("Expected \"n:e\" (base64url).", nameof(publicKey));
            return new RSAParameters
            {
                Modulus = FromBase64Url(parts[0]),
                Exponent = FromBase64Url(parts[1])
            };
        }

        public static byte[] FromBase64Url(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }

        public static string ToBase64Url(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
