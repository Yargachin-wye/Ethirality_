import { RunLimits } from "./types.ts";

// Board row joined with its ruleset (`select("*, rulesets!inner(*)")`).
export function limitsFromBoard(
  board: Record<string, any> | null | undefined,
): RunLimits {
  const rs = board?.rulesets;
  return {
    rulesetId: board?.ruleset_id,
    allowedUpgradeIds: rs?.allowed_upgrade_ids ?? [],
    fixedDeltaTime: rs?.fixed_delta_time ?? 0.02,
    maxVerticalSpeed: rs?.max_vertical_speed ?? 30,
    maxHp: rs?.max_hp ?? 100,
    maxSessionSeconds: board?.max_session_seconds ?? 7200,
    maxPauseSeconds: board?.max_pause_seconds ?? 900,
    minHistogramRunSeconds: 30,
    heightToleranceUnits: 100, // +-1 game unit around checkpoint-derived height
  };
}
