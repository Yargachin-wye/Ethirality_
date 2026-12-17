import {
  assertEquals,
  assertRejects,
} from "https://deno.land/std@0.224.0/assert/mod.ts";
import {
  decryptEnvelope,
  encryptEnvelope,
  importPrivateKey,
  isEnvelope,
} from "../functions/_shared/logcrypto.ts";

const pair = await crypto.subtle.generateKey(
  {
    name: "RSA-OAEP",
    modulusLength: 2048,
    publicExponent: new Uint8Array([1, 0, 1]),
    hash: "SHA-1",
  },
  true,
  ["encrypt", "decrypt"],
);
const publicJwk = await crypto.subtle.exportKey("jwk", pair.publicKey);
const privateKey = await importPrivateKey(await crypto.subtle.exportKey("jwk", pair.privateKey));

Deno.test("envelope round-trips and hides the plaintext", async () => {
  const plain = JSON.stringify({ seq: 0, checkpoints: [{ y: 12.5 }] });
  const env = await encryptEnvelope(plain, publicJwk);
  assertEquals(isEnvelope(env), true);
  assertEquals(env.ct.includes("checkpoints"), false);
  assertEquals(await decryptEnvelope(env, privateKey), plain);
});

Deno.test("tampered ciphertext fails the MAC", async () => {
  const env = await encryptEnvelope("hello", publicJwk);
  const bytes = atob(env.ct).split("");
  bytes[0] = String.fromCharCode(bytes[0].charCodeAt(0) ^ 1);
  await assertRejects(() => decryptEnvelope({ ...env, ct: btoa(bytes.join("")) }, privateKey));
});

Deno.test("a different private key cannot open the envelope", async () => {
  const other = await crypto.subtle.generateKey(
    {
      name: "RSA-OAEP",
      modulusLength: 2048,
      publicExponent: new Uint8Array([1, 0, 1]),
      hash: "SHA-1",
    },
    true,
    ["decrypt"],
  );
  const env = await encryptEnvelope("hello", publicJwk);
  const otherKey = await importPrivateKey(await crypto.subtle.exportKey("jwk", other.privateKey));
  await assertRejects(() => decryptEnvelope(env, otherKey));
});
