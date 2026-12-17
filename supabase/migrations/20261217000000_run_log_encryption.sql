-- Encrypted run logs + two-stage verification.
--  * run_chunks.envelope holds the client-encrypted chunk (RSA-OAEP + AES-CBC);
--    payload stays only for servers without RUN_LOG_PRIVATE_KEY (dev/tests).
--  * runs.start_y/max_y/chunk_count/last_chunk_hash are aggregates maintained
--    at chunk ingest so /finish can run its quick checks without reading logs.
--  * runs.deep_status drives the cron `tasks/deep-verify` over decrypted logs.

alter table run_chunks alter column payload drop not null;
alter table run_chunks add column envelope jsonb;
alter table run_chunks add constraint run_chunks_has_body
    check (payload is not null or envelope is not null);

alter table runs
    add column start_y          double precision,
    add column max_y            double precision,
    add column chunk_count      int  not null default 0,
    add column last_chunk_hash  text,
    add column deep_status      text not null default 'pending'
        check (deep_status in ('pending', 'done', 'error')),
    add column deep_checked_at  timestamptz;

create index runs_deep_pending_idx
    on runs (finished_at)
    where status = 'finished' and verdict = 'verified' and deep_status = 'pending';

-- Moderation notes must outlive the entry they were written about.
alter table moderation
    drop constraint if exists moderation_entry_leaderboard_id_entry_player_id_fkey;

-- A run rejected by the deep check loses its board entry; the player falls
-- back to their best remaining verified run on that board, if any.
create or replace function revoke_entry(p_run_id uuid) returns void
language plpgsql
security definer
set search_path = public
as $$
declare
    v_board  uuid;
    v_player uuid;
    v_next   record;
begin
    select leaderboard_id, player_id into v_board, v_player
    from runs where run_id = p_run_id;
    if v_board is null then return; end if;

    if not exists (
        select 1 from entries
        where leaderboard_id = v_board and player_id = v_player and run_id = p_run_id
    ) then
        return;
    end if;

    select run_id, coalesce(verified_height, claimed_height, 0) as h, finished_at
    into v_next
    from runs
    where leaderboard_id = v_board and player_id = v_player
      and run_id <> p_run_id and verdict = 'verified'
    order by coalesce(verified_height, claimed_height, 0) desc
    limit 1;

    if v_next.run_id is null then
        delete from entries where leaderboard_id = v_board and player_id = v_player;
    else
        update entries
        set run_id = v_next.run_id,
            height_units = v_next.h,
            achieved_at = v_next.finished_at
        where leaderboard_id = v_board and player_id = v_player;
    end if;
end;
$$;

revoke all on function revoke_entry(uuid) from anon, authenticated;
