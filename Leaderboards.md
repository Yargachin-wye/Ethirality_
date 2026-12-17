# Перезапуск сезона

**Выполняйте в Supabase → SQL Editor.**

[Открыть Supabase SQL Editor](https://supabase.com/dashboard/project/eqvvonxvcdldgvkzdzjq/sql/new)

> **Статус:** миграция `20261217000001_leaderboard_opens_at.sql` (колонка `opens_at`) применена, функции `leaderboards` и `runs` задеплоены на production (17.12.2026). Повторять не нужно.
> При изменении кода функций деплой: `supabase functions deploy leaderboards runs --remote=eqvvonxvcdldgvkzdzjq --yes` (в **терминале**, не в SQL Editor; нужен `SUPABASE_ACCESS_TOKEN`).

> **Важно:** статус старой доски нужно устанавливать в `archived`, а не в `closed`. В схеме допустимы только `open`, `closing` и `archived`.

## Таймер в клиенте

- До `opens_at` в рейтинге показывается «До начала сезона: …».
- После `opens_at` тот же таймер меняется на «До конца сезона: …» (считает до `closes_at`).
- `opens_at = NULL` — сезон уже идёт, показывается только таймер до конца.
- Время в БД хранится в UTC; указывайте точное время с часовым поясом (`+00`, `+03` и т.д.).
- Таймер считает по часам устройства игрока; сервер проверяет время сам.
- Если `closes_at` прошло, таймер показывает «Сезон завершён».

## SQL: запланировать новый сезон

```sql
-- 1. Старую доску архивируйте, когда она должна закончиться
--    (можно сразу, если новый сезон заменяет её немедленно).
UPDATE leaderboards
SET status = 'archived'
WHERE status = 'open';
```
```sql
-- 2. Новая доска: стартует в точное время, идёт 7 дней.
--    Новый seed = новый мир.
INSERT INTO leaderboards (ruleset_id, seed, status, opens_at, closes_at, max_session_seconds, max_pause_seconds)
VALUES (
  'openworld-height-v1', 4, 'open',
  '2026-12-20 18:00:00+03',                             -- начало сезона
  '2026-12-20 18:00:00+03'::timestamptz + interval '7 days',  -- конец сезона
  7200, 900
);
```

## Правила

- **Должна быть одна открытая доска.** Клиент и сервер берут самую новую (по `created_at`) из открытых, поэтому предыдущую архивируйте.
- **Запланированный сезон перекрывает текущий сразу после `INSERT`.** Пока новая доска не началась, игроки видят отсчёт до её старта и играть не могут (`leaderboard_not_started`). Поэтому вставляйте новую доску ближе к концу старой, а старую архивируйте, когда она закончилась.
- **Меняйте `seed` при каждом перезапуске.** Он определяет генерацию мира.
- **До `opens_at` забеги не стартуют.** Сервер отвечает `leaderboard_not_started`.
- **После `closes_at` новые забеги не стартуют.** Сервер отвечает `leaderboard_closed`. Уже начатые забеги можно завершить.
- **`max_session_seconds` не должен превышать время до закрытия.** Иначе забег может начаться перед самым концом сезона.

## Дополнительные SQL-команды

### Сдвинуть начало сезона

```sql
UPDATE leaderboards
SET opens_at = '2026-12-21 12:00:00+03'
WHERE status = 'open';
```

### Начать сезон прямо сейчас

```sql
UPDATE leaderboards
SET opens_at = NOW()
WHERE status = 'open';
```

### Закрыть сезон досрочно

```sql
UPDATE leaderboards
SET closes_at = NOW()
WHERE status = 'open';
```
