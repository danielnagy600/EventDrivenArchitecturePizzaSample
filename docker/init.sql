-- Csak a legelső indításkor fut le (üres volume esetén).
-- Újrafuttatás: docker compose down -v  (TÖRLI az adatokat), majd docker compose up -d

-- OrderApi saját adata
CREATE TABLE orders (
    id            uuid        PRIMARY KEY,
    customer_name text        NOT NULL,
    pizza         text        NOT NULL,
    status        text        NOT NULL,
    created_at    timestamptz NOT NULL,
    updated_at    timestamptz NOT NULL
);

-- OUTBOX: kiküldendő események (az üzleti adattal egy tranzakcióban kerülnek ide)
CREATE TABLE outbox_messages (
    id           uuid        PRIMARY KEY,   -- = RabbitMQ MessageId
    source       text        NOT NULL,      -- melyik szolgáltatás írta (az küldi ki)
    routing_key  text        NOT NULL,
    type         text        NOT NULL,
    payload      jsonb       NOT NULL,
    created_at   timestamptz NOT NULL,
    published_at timestamptz NULL           -- NULL = még nincs elküldve
);
CREATE INDEX ix_outbox_unpublished ON outbox_messages (source, created_at) WHERE published_at IS NULL;

-- INBOX: melyik consumer melyik üzenetet dolgozta már fel (idempotencia)
CREATE TABLE processed_messages (
    consumer     text        NOT NULL,
    message_id   uuid        NOT NULL,
    processed_at timestamptz NOT NULL,
    PRIMARY KEY (consumer, message_id)
);

-- Audit szolgáltatás naplója
CREATE TABLE event_log (
    id          bigserial   PRIMARY KEY,
    message_id  uuid        NOT NULL,
    routing_key text        NOT NULL,
    type        text        NOT NULL,
    payload     jsonb       NOT NULL,
    received_at timestamptz NOT NULL
);
