-- A run as a client reports it while it is played (contract/run). Apart from "runs", which are the player's own word.
CREATE TABLE live_runs (
    id         uuid PRIMARY KEY,
    -- SHA-256 of the key that whoever writes to the run must know.
    key_hash   bytea NOT NULL,
    code       varchar(64) NOT NULL,
    source     varchar(16) NOT NULL,
    -- The number of the last event stored.
    through    integer NOT NULL,
    ended      boolean NOT NULL,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL
);

-- Each event once, by its number.
CREATE TABLE live_events (
    run_id uuid NOT NULL REFERENCES live_runs (id) ON DELETE CASCADE,
    number integer NOT NULL,
    event  jsonb NOT NULL,
    PRIMARY KEY (run_id, number)
);
