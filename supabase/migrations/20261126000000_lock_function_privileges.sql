-- EXECUTE is granted to PUBLIC by default, so anon/authenticated could call these
-- security definer functions through /rest/v1/rpc/. Only service_role may.
revoke all on function record_entry(uuid, uuid, bigint, uuid) from public, anon, authenticated;
revoke all on function expire_stale_runs() from public, anon, authenticated;
grant execute on function record_entry(uuid, uuid, bigint, uuid) to service_role;
grant execute on function expire_stale_runs() to service_role;
