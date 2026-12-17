// Generates the RSA key pair for run-log encryption.
//   deno run --allow-write supabase/tools/gen_log_key.ts [out-dir]
// Writes <out-dir>/run_log_private.jwk (NEVER commit it) and prints:
//   supabase secrets set RUN_LOG_PRIVATE_KEY="$(cat run_log_private.jwk)"
//   the public key "n:e" for LeaderboardConfig.logPublicKey (safe to ship).

const outDir = Deno.args[0] ?? ".";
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
const priv = await crypto.subtle.exportKey("jwk", pair.privateKey);
const pub = await crypto.subtle.exportKey("jwk", pair.publicKey);
const path = `${outDir}/run_log_private.jwk`;
await Deno.writeTextFile(path, JSON.stringify(priv), { createNew: true, mode: 0o600 });
console.log(`private key written to ${path} (set it as RUN_LOG_PRIVATE_KEY, then keep it offline)`);
console.log(`public key (LeaderboardConfig.logPublicKey): ${pub.n}:${pub.e}`);
