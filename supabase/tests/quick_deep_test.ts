// Quick (/finish) and deep (cron) verification on generated runs.

import {
  assertEquals,
  assertStringIncludes,
} from "https://deno.land/std@0.224.0/assert/mod.ts";
import {
  RunSummary,
  verifyDeep,
  verifyQuick,
  VerifyInput,
} from "../functions/_shared/verify.ts";
import { cloneRun, GeneratedRun, genHonestRun, LIMITS } from "./gen.ts";

const honest = await genHonestRun();

// What the runs function accumulates while chunks arrive.
function summarize(run: GeneratedRun): RunSummary {
  const cps = run.chunks.flatMap((c) => c.payload.checkpoints);
  const last = run.chunks[run.chunks.length - 1];
  return {
    chunkCount: run.chunks.length,
    lastChunkHash: last.hash,
    lastChunkTick: last.payload.tick,
    startY: cps[0].y,
    maxY: Math.max(...cps.map((c) => c.y)),
  };
}

function quick(run: GeneratedRun, summary = summarize(run)) {
  return verifyQuick({
    summary,
    finish: run.finish,
    wallElapsedSeconds: run.wallElapsedSeconds,
    genesisHash: run.genesisHash,
    limits: LIMITS,
  });
}

function deepInput(run: GeneratedRun): VerifyInput {
  return {
    chunks: run.chunks,
    finish: run.finish,
    wallElapsedSeconds: run.wallElapsedSeconds,
    genesisHash: run.genesisHash,
    limits: LIMITS,
  };
}

function assertQuickRejected(run: GeneratedRun, code: string, summary?: RunSummary) {
  const r = quick(run, summary);
  assertEquals(r.verdict, "rejected");
  if (r.verdict === "rejected") assertStringIncludes(r.rejectReason, `${code}:`);
}

Deno.test("quick: honest run verifies from the summary alone", () => {
  const r = quick(honest);
  assertEquals(r.verdict, "verified");
});

Deno.test("quick P1: speedhack", () => {
  const run = cloneRun(honest);
  run.wallElapsedSeconds = run.totalTicks * LIMITS.fixedDeltaTime * 0.5;
  assertQuickRejected(run, "P1");
});

Deno.test("quick P7: inflated claimed height", () => {
  const run = cloneRun(honest);
  run.finish.heightUnits += 5000;
  assertQuickRejected(run, "P7");
});

Deno.test("quick P10: truncated log (lastHash is not the last chunk)", () => {
  const run = cloneRun(honest);
  const s = summarize(run);
  s.lastChunkHash = run.chunks[run.chunks.length - 2].hash;
  assertQuickRejected(run, "P10", s);
});

Deno.test("quick P10: finish tick before the last chunk", () => {
  const run = cloneRun(honest);
  run.finish.tick = 10;
  assertQuickRejected(run, "P10", { ...summarize(run), lastChunkTick: 4000 });
});

Deno.test("deep: honest run is ok", () => {
  assertEquals(verifyDeep(deepInput(honest)).outcome, "ok");
});

Deno.test("deep: teleport is a hard reject", () => {
  const run = cloneRun(honest);
  const mid = run.chunks[5].payload.checkpoints.find((c) => c.tick === 2600)!;
  mid.y += 500;
  mid.vy = 10;
  const r = verifyDeep(deepInput(run));
  assertEquals(r.outcome, "rejected");
});

Deno.test("deep: soft heuristics send the run to review, not reject", () => {
  const run = cloneRun(honest);
  // an upgrade that is not in the ruleset passes P1/P3/P7/P9/P10 but trips P6
  const cp = run.chunks[6].payload.checkpoints.at(-1)!;
  cp.upgrades = [99];
  const r = verifyDeep(deepInput(run));
  assertEquals(r.outcome, "review");
  if (r.outcome === "review") assertStringIncludes(r.reasons.join(";"), "P6");
});
