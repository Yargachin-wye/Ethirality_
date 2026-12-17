// Edge Function `tasks` — TZ section 3 / section 5.
//   POST /tasks/review-scan  (hourly cron, service_role only)
// S1: height_units > p99 of the board          -> review
// S2: player < 3 finished runs and top-10      -> review
// S3: input histogram flat/zero vs median      -> review
// S4: device_hash on >2 accounts in the top    -> review all
// S5 (GA vs DB population reconcile) is manual per TZ — not implemented here.
//   POST /tasks/deep-verify  (cron every few minutes, service_role only)
// Decrypts the stored logs of finished+verified runs and runs the full P1-P10
// pass: hard failures -> rejected (entry revoked), heuristics -> review.

import { env, err, isServiceRole, json, serverError, serviceClient } from "../_shared/api.ts";
import { deriveSessionKey, genesisHash } from "../_shared/crypto.ts";
import { limitsFromBoard } from "../_shared/limits.ts";
import { decryptEnvelope, LogEnvelope, loadPrivateKey } from "../_shared/logcrypto.ts";
import { ChunkPayload } from "../_shared/types.ts";
import { StoredChunk, verifyDeep } from "../_shared/verify.ts";

interface Flag {
  leaderboardId: string;
  playerId: string;
  runId: string;
  rule: string;
  note: string;
}

function percentile(values: number[], p: number): number {
  const s = [...values].sort((a, b) => a - b);
  if (s.length === 0) return 0;
  const idx = (s.length - 1) * p;
  const lo = Math.floor(idx), hi = Math.ceil(idx);
  return s[lo] + (s[hi] - s[lo]) * (idx - lo);
}

function median(values: number[]): number {
  return percentile(values, 0.5);
}

async function scanBoard(boardId: string, flags: Flag[]): Promise<void> {
  const db = serviceClient();
  const { data: rows } = await db
    .from("entries")
    .select(
      "player_id, height_units, run_id, players!inner(device_hash), runs!inner(verdict)",
    )
    .eq("leaderboard_id", boardId)
    .eq("runs.verdict", "verified")
    .order("height_units", { ascending: false })
    .limit(100);
  const entries = rows ?? [];
  if (entries.length === 0) return;

  const flag = (e: (typeof entries)[number], rule: string, note: string) =>
    flags.push({
      leaderboardId: boardId,
      playerId: e.player_id as string,
      runId: e.run_id as string,
      rule,
      note,
    });

  // S1: above p99 (only when the board has enough entries to be meaningful)
  if (entries.length >= 10) {
    const p99 = percentile(entries.map((e) => e.height_units as number), 0.99);
    for (const e of entries) {
      if ((e.height_units as number) > p99) {
        flag(e, "S1", `height ${e.height_units} > p99 ${p99.toFixed(0)}`);
      }
    }
  }

  // S2: new account (<3 finished runs total) inside the top-10
  for (const [i, e] of entries.entries()) {
    if (i >= 10) break;
    const { count } = await db
      .from("runs")
      .select("run_id", { count: "exact", head: true })
      .eq("player_id", e.player_id)
      .eq("status", "finished");
    if ((count ?? 0) < 3) {
      flag(e, "S2", `top-10 entry with only ${count ?? 0} finished runs`);
    }
  }

  // S3: aggregate input histograms across the entry runs; flag zero-total or
  // dominant-kind share far below the board median (suspiciously flat input)
  const shares: { e: (typeof entries)[number]; total: number; dom: number }[] = [];
  for (const e of entries) {
    const chunks = await loadChunks(e.run_id as string, loadPrivateKey());
    const hist: Record<string, number> = {};
    for (const c of chunks) {
      const h = c.payload.inputHistogram ?? {};
      for (const [k, v] of Object.entries(h)) hist[k] = (hist[k] ?? 0) + v;
    }
    const total = Object.values(hist).reduce((a, b) => a + b, 0);
    const dom = total > 0 ? Math.max(...Object.values(hist)) / total : 0;
    shares.push({ e, total, dom });
  }
  const medDom = median(shares.filter((s) => s.total > 0).map((s) => s.dom));
  for (const s of shares) {
    if (s.total === 0) flag(s.e, "S3", "zero input histogram");
    else if (medDom > 0 && s.dom < medDom * 0.5) {
      flag(s.e, "S3", `dominant input share ${s.dom.toFixed(2)} vs median ${medDom.toFixed(2)}`);
    }
  }

  // S4: same device_hash on >2 player accounts in the top
  const byDevice = new Map<string, typeof entries>();
  for (const e of entries) {
    const joined = e.players as unknown as
      | { device_hash: string | null }
      | { device_hash: string | null }[];
    const dh = (Array.isArray(joined) ? joined[0] : joined)?.device_hash;
    if (!dh) continue;
    const list = byDevice.get(dh) ?? [];
    list.push(e);
    byDevice.set(dh, list);
  }
  for (const [dh, list] of byDevice) {
    if (list.length > 2) {
      for (const e of list) {
        flag(e, "S4", `device_hash ${dh.slice(0, 8)}… on ${list.length} accounts`);
      }
    }
  }
}

// ---------- deep-verify: full check of finished runs over the decrypted log

const DEEP_BATCH = 25;

async function loadChunks(
  runId: string,
  privateKey: Promise<CryptoKey> | null,
): Promise<StoredChunk[]> {
  const { data, error } = await serviceClient()
    .from("run_chunks")
    .select("seq, payload, envelope, chunk_hash")
    .eq("run_id", runId)
    .order("seq", { ascending: true });
  if (error) throw error;
  const out: StoredChunk[] = [];
  for (const r of data ?? []) {
    let payload = r.payload as ChunkPayload | null;
    if (payload === null) {
      if (privateKey === null) throw new Error("log_key_missing");
      payload = JSON.parse(
        await decryptEnvelope(r.envelope as LogEnvelope, await privateKey),
      ) as ChunkPayload;
    }
    out.push({ seq: r.seq as number, payload, hash: r.chunk_hash as string });
  }
  return out;
}

async function deepVerify(): Promise<Response> {
  const db = serviceClient();
  const privateKey = loadPrivateKey();
  const { data: runs, error } = await db
    .from("runs")
    .select("*")
    .eq("status", "finished")
    .eq("verdict", "verified")
    .eq("deep_status", "pending")
    .order("finished_at", { ascending: true })
    .limit(DEEP_BATCH);
  if (error) return serverError("db_error", error);

  const boards = new Map<string, ReturnType<typeof limitsFromBoard>>();
  const tally = { checked: 0, ok: 0, rejected: 0, review: 0, error: 0 };

  for (const run of runs ?? []) {
    const runId = run.run_id as string;
    try {
      let limits = boards.get(run.leaderboard_id);
      if (!limits) {
        const { data: board } = await db
          .from("leaderboards")
          .select("*, rulesets!inner(*)")
          .eq("id", run.leaderboard_id)
          .single();
        limits = limitsFromBoard(board);
        boards.set(run.leaderboard_id, limits);
      }
      const sessionKey = await deriveSessionKey(env("RUN_SESSION_SECRET"), runId);
      const result = verifyDeep({
        chunks: await loadChunks(runId, privateKey),
        finish: {
          tick: run.last_tick as number,
          heightUnits: run.claimed_height as number,
          endReason: (run.end_reason as string | null) ?? "unknown",
          lastHash: run.last_chunk_hash as string,
        },
        wallElapsedSeconds:
          (new Date(run.finished_at as string).getTime() -
            new Date(run.started_at as string).getTime()) / 1000,
        genesisHash: await genesisHash(runId, sessionKey),
        limits,
      });
      const base = { deep_status: "done", deep_checked_at: new Date().toISOString() };
      tally.checked++;
      if (result.outcome === "ok") {
        tally.ok++;
        await db.from("runs").update(base).eq("run_id", runId);
      } else if (result.outcome === "rejected") {
        tally.rejected++;
        await db.from("runs").update({
          ...base,
          verdict: "rejected",
          reject_reason: `deep ${result.reason}`,
          verified_height: null,
        }).eq("run_id", runId);
        await db.rpc("revoke_entry", { p_run_id: runId });
      } else {
        tally.review++;
        await db.from("runs").update({
          ...base,
          verdict: "review",
          reject_reason: `deep ${result.reasons.join("; ")}`,
        }).eq("run_id", runId);
      }
    } catch (e) {
      // undecryptable/missing log: leave the verdict, mark for an admin
      console.error("deep-verify", runId, e);
      tally.error++;
      await db.from("runs").update({
        deep_status: "error",
        deep_checked_at: new Date().toISOString(),
      }).eq("run_id", runId);
    }
  }
  return json(tally);
}

Deno.serve(async (req) => {
  try {
    const parts = new URL(req.url).pathname.split("/").filter(Boolean);
    if (parts[0] === "tasks") parts.shift();
    if (req.method !== "POST" || !["review-scan", "deep-verify"].includes(parts[0])) {
      return err(404, "not_found");
    }
    if (!isServiceRole(req)) return err(403, "forbidden");
    if (parts[0] === "deep-verify") return await deepVerify();

    const db = serviceClient();
    const { data: boards } = await db
      .from("leaderboards")
      .select("id")
      .in("status", ["open", "closing"]);

    const flags: Flag[] = [];
    for (const b of boards ?? []) await scanBoard(b.id as string, flags);

    const seen = new Set<string>();
    for (const f of flags) {
      if (seen.has(f.runId)) continue; // one moderation row per run per scan
      seen.add(f.runId);
      await db.from("runs").update({ verdict: "review" })
        .eq("run_id", f.runId).eq("verdict", "verified");
      await db.from("moderation").insert({
        entry_leaderboard_id: f.leaderboardId,
        entry_player_id: f.playerId,
        action: "review",
        note: `${f.rule}: ${f.note}`,
      });
    }
    return json({ scanned: boards?.length ?? 0, flagged: seen.size });
  } catch (e) {
    return serverError("internal", e);
  }
});
