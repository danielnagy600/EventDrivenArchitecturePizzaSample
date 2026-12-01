# 🍕 PizzaTracker – Event Driven Architecture + RabbitMQ minta

Egy pizzéria rendelési folyamata **eseményvezérelt (event driven) architektúrával**.
Négy független .NET szolgáltatásból áll, amelyek **soha nem hívják egymást közvetlenül** –
csak eseményeket küldenek és fogadnak **RabbitMQ**-n keresztül. Az adatokat **PostgreSQL** tárolja.

A cél nem egy valódi alkalmazás, hanem egy kicsi, végigkövethető példa a
RabbitMQ és az event driven minták legfontosabb elemeire.

---

## Tartalom

- [Mit mutat meg?](#mit-mutat-meg)
- [Architektúra](#architektúra)
- [Indítás](#indítás)
- [Hogyan próbáld ki?](#hogyan-próbáld-ki)
- [Egy rendelés útja lépésről lépésre](#egy-rendelés-útja-lépésről-lépésre)
- [Fogalmak és hol vannak a kódban](#fogalmak-és-hol-vannak-a-kódban)
- [Adatbázis](#adatbázis)
- [Projektstruktúra](#projektstruktúra)
- [Egyszerűsítések](#egyszerűsítések)

---

## Mit mutat meg?

**RabbitMQ**
- Topic exchange, routing key, binding (`*` és `#` minták)
- Egy esemény több queue-ba (fan-out)
- Competing consumers – két Kitchen példány osztozik egy queue-n
- Prefetch (QoS), manuális ack / nack
- Dead letter queue
- Tartós (durable) queue és perzisztens üzenet
- Publisher confirms

**Event driven minták (PostgreSQL-lel)**
- Transactional outbox
- Idempotens consumer (inbox tábla)
- `FOR UPDATE SKIP LOCKED`
- Laza csatolás: egy új szolgáltatás (Audit) bekötése a többiek módosítása nélkül

---

## Architektúra

### A szolgáltatások

| Szolgáltatás | Mit csinál | Fogad | Küld |
|---|---|---|---|
| **OrderApi** (web, `:5080`) | Rendelést fogad, mutatja a státuszt, kiszolgálja a felületet | `order.baked`, `order.delivered` | `order.placed` |
| **Kitchen** (2 példány) | Megsüti a pizzát (4 mp) | `order.placed` | `order.baked` |
| **Delivery** | Kiszállítja (3 mp) | `order.baked` | `order.delivered` |
| **Audit** | Minden eseményt naplóz | `order.#` (mindent) | – |

### A folyamat

```mermaid
flowchart TD
    UI[Böngésző<br/>Rendelés gomb] -->|POST /orders| API1[OrderApi<br/>DB: orders + outbox]
    API1 -->|order.placed| K[Kitchen<br/>süt 4 mp]
    K -->|order.baked| D[Delivery<br/>kiszállít 3 mp]
    K -->|order.baked| API2[OrderApi<br/>status = Baked]
    D -->|order.delivered| API3[OrderApi<br/>status = Delivered]

    API1 -.->|order.placed| A[Audit<br/>event_log]
    K -.->|order.baked| A
    D -.->|order.delivered| A
```

### RabbitMQ topológia

Egy **topic exchange** (`pizza.events`) fogad minden eseményt, és a **bindingok** alapján
másolja őket a queue-kba. A küldő nem tudja, ki fogja megkapni – csak egy routing key-t ad meg.

```mermaid
flowchart LR
    P[Publisherek] --> X{{pizza.events<br/>topic exchange}}
    X -->|order.placed| Q1[kitchen]
    X -->|order.baked| Q2[delivery]
    X -->|order.baked| Q3[order-api.baked]
    X -->|order.delivered| Q4[order-api.delivered]
    X -->|order.#| Q5[audit]

    Q1 & Q2 & Q3 & Q4 & Q5 -.->|nack| DLX{{pizza.dead-letter<br/>fanout}} --> DLQ[dead-letter]
```

A teljes topológia egy helyen: [RabbitMqTopology.cs](src/PizzaTracker.Shared/Messaging/RabbitMqTopology.cs).

### Az ismétlődő minta

Minden szolgáltatás ugyanazt csinálja:

```
üzenetet kap  →  elvégzi a dolgát  →  ha van mondanivalója, outboxba írja  →  háttérfolyamat kiküldi
```

---

## Indítás

### Előfeltételek
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (fusson)
- PowerShell 7 (`pwsh`) a `run-all.ps1`-hez

### Egy paranccsal

Egy **normál terminálból** (Windows Terminal / PowerShell):

```powershell
./run-all.ps1
```

Ez elindítja a RabbitMQ-t és a PostgreSQL-t (Docker), lefordítja a solutiont, majd minden
szolgáltatást **külön ablakban** indít – a Kitchenből kettőt.

> Egyes beágyazott terminálok (pl. IDE-be épített panel) a parancs végén leállítják az
> általuk indított ablakokat. Ha a szolgáltatások nem maradnak futva, használd a kézi indítást.

### Kézzel

```powershell
docker compose up -d
dotnet build
```

Majd öt külön terminálban:

```powershell
dotnet run --project src/PizzaTracker.OrderApi
dotnet run --project src/PizzaTracker.Kitchen
dotnet run --project src/PizzaTracker.Kitchen
dotnet run --project src/PizzaTracker.Delivery
dotnet run --project src/PizzaTracker.Audit
```

### Címek

| Mi | Cím | Belépés |
|---|---|---|
| Felület | http://localhost:5080 | – |
| RabbitMQ Management | http://localhost:15673 | `guest` / `guest` |
| PostgreSQL | `localhost:5435` | db / user / jelszó: `pizza` |

A portok szándékosan nem az alapértelmezettek (5672, 5432), hogy ne ütközzenek más,
gépen futó RabbitMQ / PostgreSQL példányokkal. Beállítva: [Settings.cs](src/PizzaTracker.Shared/Settings.cs) és [docker-compose.yml](docker-compose.yml).

### Leállítás

```powershell
docker compose down      # adatok megmaradnak
docker compose down -v   # adatok is törlődnek (az init.sql újra lefut a következő indításkor)
```

---

## Hogyan próbáld ki?

Nyisd meg a http://localhost:5080 oldalt, és figyeld közben a szolgáltatások ablakait.

| Kísérlet | Mit csinálj | Mit látsz | Mit mutat |
|---|---|---|---|
| **Alap folyamat** | Rendelés gomb | 🧾 Leadva → 🔥 Megsült → ✅ Kiszállítva | Eseménylánc szolgáltatások között |
| **Competing consumers** | „5 rendelés egyszerre” | A két Kitchen ablak felváltva süt | Két consumer egy queue-n |
| **Dead letter queue** | Rendelj **Hawaii**-t | A Kitchen elutasítja, a rendelés „Leadva” marad. Management UI → Queues → `dead-letter` → *Get messages* | nack → DLX → DLQ |
| **Idempotencia** | ♻️ gomb egy rendelésnél | Kitchen / Audit log: `Duplikátum, kihagyva` | Inbox tábla |
| **Outbox** | `docker stop pizza-rabbitmq`, rendelj, majd `docker start pizza-rabbitmq` | A rendelés azonnal mentődik, az esemény az indítás után megy ki | Transactional outbox |
| **Tartósság** | Állítsd le a Delivery-t, rendelj, indítsd újra | A Delivery behozza a lemaradást | Durable queue |
| **Bindingok** | Management UI → Exchanges → `pizza.events` | Az 5 szabály (queue + routing key) | Topic exchange |

---

## Egy rendelés útja lépésről lépésre

### 1. Böngésző → OrderApi

[index.html](src/PizzaTracker.OrderApi/wwwroot/index.html) – a Rendelés gomb HTTP kérést küld:

```js
await fetch('/orders', { method: 'POST', body: JSON.stringify({ customerName, pizza }) ... });
```

[Program.cs](src/PizzaTracker.OrderApi/Program.cs) – a `MapPost("/orders")` végpont fogadja:

```csharp
db.Orders.Add(order);                                                         // a rendelés
db.OutboxMessages.Add(OutboxMessage.Create("order.placed", new OrderPlaced(...)));  // az esemény
await db.SaveChangesAsync();                                                  // EGY tranzakció
return Results.Created(...);
```

Az adatbázisba **egy tranzakcióban** kerül be a rendelés és a kiküldendő esemény.
**A RabbitMQ ekkor még nem tud semmiről.**

### 2. OutboxPublisher → RabbitMQ (max. 1 mp)

[OutboxPublisher.cs](src/PizzaTracker.Shared/Messaging/OutboxPublisher.cs) – minden szolgáltatásban fut
a háttérben (`AddHostedService`), másodpercenként:

```sql
SELECT * FROM outbox_messages
WHERE published_at IS NULL AND source = 'PizzaTracker.OrderApi'
FOR UPDATE SKIP LOCKED
```

```csharp
await channel.BasicPublishAsync("pizza.events", "order.placed", mandatory: true, properties, body);
message.PublishedAt = DateTime.UtcNow;
```

A `BasicPublishAsync` megvárja, amíg a broker visszaigazolja az átvételt (publisher confirm).

### 3. RabbitMQ szétosztja

A `pizza.events` exchange a bindingok alapján másolatot tesz a `kitchen` (`order.placed`)
és az `audit` (`order.#`) queue-ba. Ezt nem a mi kódunk csinálja, hanem a RabbitMQ – a
szabályokat a [RabbitMqTopology.cs](src/PizzaTracker.Shared/Messaging/RabbitMqTopology.cs)
adta meg induláskor (`QueueBindAsync`).

### 4. Kitchen fogadja

[RabbitMqConsumerService.cs](src/PizzaTracker.Shared/Messaging/RabbitMqConsumerService.cs) – közös alap minden consumernek:

```csharp
BEGIN;
INSERT INTO processed_messages (consumer, message_id) VALUES ('kitchen', 'A1') ON CONFLICT DO NOTHING;
   → ha 0 sor: duplikátum, kihagyja
await HandleAsync(message, db, ct);     // ← a szolgáltatás saját logikája
await db.SaveChangesAsync();
COMMIT;
await channel.BasicAckAsync(...);       // "feldolgoztam, törölheted"
```

Hiba esetén: rollback + `BasicNackAsync(requeue: false)` → az üzenet a dead-letter queue-ba kerül.

[KitchenConsumer.cs](src/PizzaTracker.Kitchen/KitchenConsumer.cs) – a konyha saját logikája:

```csharp
var order = message.Deserialize<OrderPlaced>();
await Task.Delay(TimeSpan.FromSeconds(4), ct);                         // "sütés"
db.OutboxMessages.Add(OutboxMessage.Create("order.baked", new PizzaBaked(...)));  // megint outbox!
```

### 5. Ugyanez ismétlődik

A Kitchen OutboxPublisher-e kiküldi az `order.baked`-et, amit **három** szolgáltatás kap meg egyszerre:

- **OrderApi** – [OrderBakedConsumer.cs](src/PizzaTracker.OrderApi/Consumers/OrderBakedConsumer.cs): `status = Baked`
- **Delivery** – [DeliveryConsumer.cs](src/PizzaTracker.Delivery/DeliveryConsumer.cs): kiszállít, outboxba írja az `order.delivered`-et
- **Audit** – [AuditConsumer.cs](src/PizzaTracker.Audit/AuditConsumer.cs): naplóz

Végül az `order.delivered` eljut az OrderApi-hoz – [OrderDeliveredConsumer.cs](src/PizzaTracker.OrderApi/Consumers/OrderDeliveredConsumer.cs): `status = Delivered`.

### 6. Közben a felület

A böngésző másodpercenként lekéri a `GET /orders` végpontot (`setInterval(refresh, 1000)`), ezért
látszik, ahogy a státusz változik. Ez polling – a szerver nem értesíti a böngészőt.

### Összefoglalva

| Ki | Kap | Csinál | Outboxba ír |
|---|---|---|---|
| OrderApi (végpont) | HTTP POST | `orders` INSERT | `order.placed` |
| Kitchen | `order.placed` | süt 4 mp | `order.baked` |
| OrderApi (consumer) | `order.baked` | `status = Baked` | – |
| Delivery | `order.baked` | visz 3 mp | `order.delivered` |
| OrderApi (consumer) | `order.delivered` | `status = Delivered` | – |
| Audit | mindhármat | `event_log` INSERT | – |

---

## Fogalmak és hol vannak a kódban

| Fogalom | Mit jelent | Hol |
|---|---|---|
| **Event** | Egy már megtörtént tény, múlt idejű névvel | [Events/](src/PizzaTracker.Shared/Events) |
| **Exchange** | „Postaválogató” – ide küldünk, nem közvetlenül queue-ba | [ExchangeNames.cs](src/PizzaTracker.Shared/Messaging/ExchangeNames.cs) |
| **Topic exchange** | Routing key alapján oszt szét; `*` = egy szó, `#` = bármennyi | [RoutingKeys.cs](src/PizzaTracker.Shared/Messaging/RoutingKeys.cs) |
| **Queue** | Szolgáltatásonként saját „postafiók” | [QueueNames.cs](src/PizzaTracker.Shared/Messaging/QueueNames.cs) |
| **Binding** | Szabály: „ilyen routing key → ebbe a queue-ba” | [RabbitMqTopology.cs](src/PizzaTracker.Shared/Messaging/RabbitMqTopology.cs) |
| **Competing consumers** | Több példány egy queue-n → szétosztják a munkát | két Kitchen, `kitchen` queue |
| **Prefetch** | Egyszerre hány nyugtázatlan üzenetet kap egy consumer | `BasicQosAsync(prefetchCount: 1)` – [RabbitMqConsumerService.cs](src/PizzaTracker.Shared/Messaging/RabbitMqConsumerService.cs) |
| **Ack / Nack** | „Feldolgoztam” / „Nem tudom feldolgozni” | ugyanott |
| **Dead letter queue** | Ide kerülnek az elutasított üzenetek | `x-dead-letter-exchange` – [RabbitMqTopology.cs](src/PizzaTracker.Shared/Messaging/RabbitMqTopology.cs) |
| **Publisher confirm** | A broker visszaigazolja az átvételt | [OutboxPublisher.cs](src/PizzaTracker.Shared/Messaging/OutboxPublisher.cs) |
| **Transactional outbox** | Üzleti adat + esemény egy DB-tranzakcióban | [OutboxMessage.cs](src/PizzaTracker.Shared/Data/OutboxMessage.cs), [OutboxPublisher.cs](src/PizzaTracker.Shared/Messaging/OutboxPublisher.cs) |
| **Inbox / idempotencia** | Ugyanaz az üzenet kétszer ne legyen feldolgozva | `processed_messages` – [RabbitMqConsumerService.cs](src/PizzaTracker.Shared/Messaging/RabbitMqConsumerService.cs) |
| **SKIP LOCKED** | Több publisher példány ne küldje kétszer ugyanazt | [OutboxPublisher.cs](src/PizzaTracker.Shared/Messaging/OutboxPublisher.cs) |

### Miért outbox?

Ha a mentés és a küldés két külön lépés lenne:

| Mi történik | Következmény |
|---|---|
| Mentés sikerül, utána összeomlik / nem fut a RabbitMQ | A rendelés megvan, de a konyha soha nem tud róla |
| Előbb küldés, aztán a mentés hibázik | A konyha olyan rendelést süt, ami nincs is az adatbázisban |

Az outbox-szal az „üzenet kiküldése” is egy sima adatbázissor, így ugyanabba a tranzakcióba kerül.

### Miért inbox?

A RabbitMQ *legalább egyszer* (at-least-once) kézbesít: ha a consumer a commit után, de az ack
előtt összeomlik, az üzenet újra megérkezik. Az inbox tábla miatt ilyenkor nem történik meg kétszer
ugyanaz (nem sül meg két pizza).

---

## Adatbázis

A séma: [docker/init.sql](docker/init.sql) (az első indításkor fut le).

| Tábla | Ki írja | Mire |
|---|---|---|
| `orders` | csak az OrderApi | A rendelések és a státuszuk |
| `outbox_messages` | mindenki a sajátját (`source`) | Kiküldendő események |
| `processed_messages` | minden consumer | Inbox – mit dolgozott fel már (`consumer` + `message_id`) |
| `event_log` | Audit | Minden esemény naplója |

Egy rendelés után:

| Tábla | Sorok |
|---|---|
| `orders` | 1 (`Delivered`) |
| `outbox_messages` | 3 (OrderPlaced, PizzaBaked, OrderDelivered – mind elküldve) |
| `processed_messages` | 7 |
| `event_log` | 3 |

Hasznos lekérdezések:

```sql
SELECT source, type, routing_key, published_at FROM outbox_messages ORDER BY created_at DESC;
SELECT consumer, message_id, processed_at FROM processed_messages ORDER BY processed_at DESC;
SELECT routing_key, payload->>'Pizza' AS pizza, received_at FROM event_log ORDER BY id DESC;
```

---

## Projektstruktúra

```
├── docker-compose.yml           RabbitMQ + PostgreSQL
├── docker/init.sql              Adatbázis séma
├── run-all.ps1                  Minden elindítása
└── src/
    ├── PizzaTracker.Shared/     Közös kód
    │   ├── Events/              OrderPlaced, PizzaBaked, OrderDelivered
    │   ├── Data/                EF Core: DbContext, Order, OutboxMessage, EventLogEntry
    │   ├── Messaging/           Topológia, OutboxPublisher, RabbitMqConsumerService
    │   ├── PizzaInfrastructure.cs   DI regisztráció (DB, OutboxPublisher, log)
    │   └── Settings.cs          Connection stringek, portok
    ├── PizzaTracker.OrderApi/   Minimal API + wwwroot/index.html + státusz consumerek
    ├── PizzaTracker.Kitchen/    KitchenConsumer
    ├── PizzaTracker.Delivery/   DeliveryConsumer
    └── PizzaTracker.Audit/      AuditConsumer
```

Egy új szolgáltatás felvétele: egy worker projekt, egy `RabbitMqConsumerService`-ből
származó osztály (`QueueName` + `HandleAsync`), és egy új queue + binding a
`RabbitMqTopology`-ban. A meglévő szolgáltatásokhoz nem kell hozzányúlni.

---

## Egyszerűsítések

Ez egy tanuló példa, ezért néhány dolog szándékosan egyszerűbb, mint élesben:

- **Egy közös adatbázis** – élesben minden szolgáltatásnak saját adatbázisa lenne.
- **Közös Shared projekt** az eseményekkel – élesben gyakran külön verziózott contract csomag.
- **Konstansok** a beállításokhoz `appsettings.json` / környezeti változók helyett.
- **Polling** a felületen – élesben SignalR / WebSocket küldené a változást.
- **Nincs retry** – egy hibás üzenet azonnal a dead-letter queue-ba kerül (élesben késleltetett újrapróbálás jönne előtte).
- **Nincs outbox / inbox takarítás** – a táblák nőnek.

## Technológiák

.NET 10 · ASP.NET Core Minimal API · Worker Service · RabbitMQ.Client 7 · EF Core 10 + Npgsql · PostgreSQL 17 · RabbitMQ 4 · Docker Compose
