// Hybrid encryption of run-log chunks. The client (RunLogCrypto.cs) seals each
// chunk with the server's RSA public key; only the holder of the private key
// (RUN_LOG_PRIVATE_KEY, a JWK) can read it, so stored logs are opaque to
// players and to anyone with plain database access.
//
// Envelope (JSON, all binary fields standard base64):
//   k   = RSA-OAEP(SHA-1) of 64 random bytes: encKey[32] || macKey[32]
//   iv  = 16 random bytes
//   ct  = AES-256-CBC/PKCS7(encKey, iv, utf8(plaintext))
//   mac = HMAC-SHA256(macKey, iv || ct)             (encrypt-then-MAC)

import { timingSafeEqualHex, toHex } from "./crypto.ts";

export interface LogEnvelope {
  v: 1;
  k: string;
  iv: string;
  ct: string;
  mac: string;
}

export function isEnvelope(value: unknown): value is LogEnvelope {
  const e = value as Partial<LogEnvelope> | null;
  return e !== null && typeof e === "object" && e.v === 1 &&
    typeof e.k === "string" && typeof e.iv === "string" &&
    typeof e.ct === "string" && typeof e.mac === "string";
}

function b64(s: string): Uint8Array<ArrayBuffer> {
  const bin = atob(s);
  const out = new Uint8Array(new ArrayBuffer(bin.length));
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
  return out;
}

function toB64(bytes: Uint8Array): string {
  let bin = "";
  for (const b of bytes) bin += String.fromCharCode(b);
  return btoa(bin);
}

export function importPrivateKey(jwk: JsonWebKey): Promise<CryptoKey> {
  return crypto.subtle.importKey(
    "jwk",
    jwk,
    { name: "RSA-OAEP", hash: "SHA-1" },
    false,
    ["decrypt"],
  );
}

let cachedKey: Promise<CryptoKey> | null = null;

// RUN_LOG_PRIVATE_KEY unset => null (encryption not enabled on this server).
export function loadPrivateKey(): Promise<CryptoKey> | null {
  const raw = Deno.env.get("RUN_LOG_PRIVATE_KEY");
  if (!raw) return null;
  cachedKey ??= importPrivateKey(JSON.parse(raw));
  return cachedKey;
}

// Throws on any tampering: wrong RSA wrap, bad MAC, bad padding.
export async function decryptEnvelope(
  env: LogEnvelope,
  privateKey: CryptoKey,
): Promise<string> {
  const cek = new Uint8Array(
    await crypto.subtle.decrypt({ name: "RSA-OAEP" }, privateKey, b64(env.k)),
  );
  if (cek.length !== 64) throw new Error("bad key length");
  const iv = b64(env.iv);
  const ct = b64(env.ct);
  if (iv.length !== 16) throw new Error("bad iv");

  const macKey = await crypto.subtle.importKey(
    "raw",
    cek.slice(32),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"],
  );
  const signed = new Uint8Array(iv.length + ct.length);
  signed.set(iv);
  signed.set(ct, iv.length);
  const expected = toHex(await crypto.subtle.sign("HMAC", macKey, signed));
  if (!timingSafeEqualHex(toHex(b64(env.mac)), expected)) throw new Error("bad mac");

  const aes = await crypto.subtle.importKey(
    "raw",
    cek.slice(0, 32),
    { name: "AES-CBC" },
    false,
    ["decrypt"],
  );
  const plain = await crypto.subtle.decrypt({ name: "AES-CBC", iv }, aes, ct);
  return new TextDecoder().decode(plain);
}

// Mirror of the client algorithm; used by tests and admin tooling.
export async function encryptEnvelope(
  plaintext: string,
  publicJwk: JsonWebKey,
): Promise<LogEnvelope> {
  const pub = await crypto.subtle.importKey(
    "jwk",
    publicJwk,
    { name: "RSA-OAEP", hash: "SHA-1" },
    false,
    ["encrypt"],
  );
  const cek = crypto.getRandomValues(new Uint8Array(64));
  const iv = crypto.getRandomValues(new Uint8Array(16));
  const aes = await crypto.subtle.importKey(
    "raw",
    cek.slice(0, 32),
    { name: "AES-CBC" },
    false,
    ["encrypt"],
  );
  const ct = new Uint8Array(
    await crypto.subtle.encrypt(
      { name: "AES-CBC", iv },
      aes,
      new TextEncoder().encode(plaintext),
    ),
  );
  const macKey = await crypto.subtle.importKey(
    "raw",
    cek.slice(32),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"],
  );
  const signed = new Uint8Array(iv.length + ct.length);
  signed.set(iv);
  signed.set(ct, iv.length);
  const mac = new Uint8Array(await crypto.subtle.sign("HMAC", macKey, signed));
  const k = new Uint8Array(await crypto.subtle.encrypt({ name: "RSA-OAEP" }, pub, cek));
  return { v: 1, k: toB64(k), iv: toB64(iv), ct: toB64(ct), mac: toB64(mac) };
}
