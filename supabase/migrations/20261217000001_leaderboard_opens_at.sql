-- Season start time: null = the board is already running.
-- A board whose opens_at is in the future is an upcoming season: it is shown
-- in the client with a countdown and runs/start answers `leaderboard_not_started`.
alter table leaderboards add column if not exists opens_at timestamptz;
