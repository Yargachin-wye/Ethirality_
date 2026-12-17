using System;
using System.Security.Cryptography;
using System.Text;
using Leaderboard;
using NUnit.Framework;
using UnityEngine;

namespace LeaderboardTests
{
    public class RunLogCryptoTests
    {
        private static string PublicKeyOf(RSAParameters p) =>
            RunLogCrypto.ToBase64Url(p.Modulus) + ":" + RunLogCrypto.ToBase64Url(p.Exponent);

        [Serializable] private sealed class Envelope
        {
            public int v;
            public string k, iv, ct, mac;
        }

        private static string Open(string json, RSAParameters priv)
        {
            var e = JsonUtility.FromJson<Envelope>(json);
            var cek = RSA.Create().With(priv, r => r.Decrypt(Convert.FromBase64String(e.k), RSAEncryptionPadding.OaepSHA1));
            var iv = Convert.FromBase64String(e.iv);
            var ct = Convert.FromBase64String(e.ct);
            var macKey = new byte[32];
            Buffer.BlockCopy(cek, 32, macKey, 0, 32);
            var signed = new byte[iv.Length + ct.Length];
            Buffer.BlockCopy(iv, 0, signed, 0, iv.Length);
            Buffer.BlockCopy(ct, 0, signed, iv.Length, ct.Length);
            using (var hmac = new HMACSHA256(macKey))
                Assert.AreEqual(Convert.ToBase64String(hmac.ComputeHash(signed)), e.mac);
            using (var aes = Aes.Create())
            {
                aes.Key = cek.AsSpan(0, 32).ToArray();
                aes.IV = iv;
                using (var dec = aes.CreateDecryptor())
                    return Encoding.UTF8.GetString(dec.TransformFinalBlock(ct, 0, ct.Length));
            }
        }

        [Test]
        public void SealedChunkRoundTripsAndHidesPlaintext()
        {
            RSAParameters priv;
            using (var rsa = RSA.Create(2048)) priv = rsa.ExportParameters(true);
            const string body = "{\"checkpoints\":[{\"y\":12.5}],\"seq\":0}";

            string sealedBody = RunLogCrypto.Seal(body, PublicKeyOf(priv));

            StringAssert.DoesNotContain("checkpoints", sealedBody);
            Assert.AreEqual(body, Open(sealedBody, priv));
        }

        [Test]
        public void EmptyKeyLeavesBodyUntouched()
        {
            Assert.AreEqual("{}", RunLogCrypto.Seal("{}", null));
            Assert.AreEqual("{}", RunLogCrypto.Seal("{}", ""));
        }
    }

    internal static class RsaExt
    {
        public static T With<T>(this RSA rsa, RSAParameters p, Func<RSA, T> f)
        {
            using (rsa)
            {
                rsa.ImportParameters(p);
                return f(rsa);
            }
        }
    }
}
