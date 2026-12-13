# PostgreSQL Relational Schema

This document defines the persistence design for the single-store MVP and is
implemented by the versioned EF Core migration in
`src/ECommerce.Infrastructure/Migrations`. The business workflows and state transitions in
This document defines the persistence design for the single-store MVP. It is a
design artifact, not an applied migration: PostgreSQL persistence and migrations
must be implemented separately. The business workflows and state transitions in
[MVP scope and business rules](mvp-scope-and-business-rules.md) remain authoritative.

## Design conventions

- Use PostgreSQL `uuid` primary keys, generated with `gen_random_uuid()`, and
  `timestamptz` for instants. Store UTC instants.
- Use `numeric(19,4)` for all persisted prices, totals, and payment amounts. Never
  use floating-point types for money. `currency` is a three-letter ISO 4217 code
  (`varchar(3)`); amounts are decimal major currency units. The application validates
  each currency's permitted fractional digits and rounds only at explicit boundaries.
- Order items preserve product name, SKU, category name, unit price, and currency as
  purchase-time snapshots. Order address fields are also copied at checkout. Historical
  orders therefore do not depend on mutable catalog or address values.
- Use foreign keys and named `CHECK` constraints for referential and row-level
  invariants. Multi-row invariants (totals, inventory transitions, quote consumption,
  payment settlement) must be enforced in a transaction with appropriate row locks or
  conditional updates; a `CHECK` constraint cannot enforce them.
- Do not store raw refresh tokens, card numbers, security codes, or payment credentials.
  Store refresh-token digests and provider references/idempotency keys only.

## Entity relationship diagram

```mermaid
erDiagram
    users ||--o{ refresh_tokens : owns
    users ||--o{ user_roles : assigned
    roles ||--o{ user_roles : grants
    users ||--o{ addresses : saves
    users ||--o{ carts : owns
    carts ||--o{ cart_items : contains
    products ||--o{ cart_items : selected
    categories ||--o{ products : groups
    products ||--o| inventory : tracks
    products ||--o{ inventory_movements : changes
    users o|--o{ inventory_movements : records
    users ||--o{ checkout_quotes : requests
    carts ||--o{ checkout_quotes : quoted
    checkout_quotes ||--o{ checkout_quote_items : prices
    products ||--o{ checkout_quote_items : quoted
    users ||--o{ orders : places
    addresses o|--o{ orders : source_address
    checkout_quotes o|--o| orders : confirms
    orders ||--|{ order_items : snapshots
    products o|--o{ order_items : references
    orders ||--o| inventory_reservations : reserves
    inventory_reservations ||--|{ inventory_reservation_items : contains
    products ||--o{ inventory_reservation_items : reserved
    orders ||--o{ payments : attempts
    payments o|--o{ webhook_events : receives
```

`inventory_movements` records physical stock changes; reservations are tracked
separately and do not change on-hand stock until payment succeeds. `order_items.product_id`
is nullable so a retained order snapshot remains readable even if a product is eventually
purged. In normal operation products are archived, not deleted.

## Tables

Identifiers are `uuid`. Unless stated otherwise, tables use a UUID primary key,
include `created_at timestamptz NOT NULL DEFAULT now()`, and mutable records include
`updated_at timestamptz NOT NULL DEFAULT now()`. Tables with a natural or composite
primary key are called out explicitly.

### Identity and access

| Table | Columns and constraints |
|---|---|
| `users` | `email varchar(320) NOT NULL`, `password_hash text NOT NULL`, `is_active boolean NOT NULL DEFAULT true`. Unique index on `lower(email)` prevents case-variant duplicate accounts. Registration assigns Customer only; Admin role assignment is restricted to the provisioned administrative process. |
| `roles` | `name varchar(32) NOT NULL UNIQUE`; seed `Customer` and `Admin`. |
| `user_roles` | `user_id` FK to `users`, `role_id` FK to `roles`, composite primary key `(user_id, role_id)`. |
| `refresh_tokens` | `user_id` FK to `users`, `token_digest bytea NOT NULL UNIQUE`, `expires_at timestamptz NOT NULL`, nullable `revoked_at`, nullable `replaced_by_token_id` self-FK. Index `(user_id, expires_at)` supports active-token lookup and cleanup. A replaced token must belong to the same user; validate this when rotating tokens. |

### Catalog and inventory

| Table | Columns and constraints |
|---|---|
| `categories` | `name varchar(160) NOT NULL`, `description text`, `is_active boolean NOT NULL DEFAULT true`. Unique index on `lower(name)`. Archive/deactivate instead of deleting. |
| `products` | `category_id` FK to `categories` (`ON DELETE RESTRICT`), `sku varchar(64) NOT NULL UNIQUE`, `name varchar(240) NOT NULL`, `description text`, `unit_price numeric(19,4) NOT NULL CHECK (unit_price > 0)`, `currency varchar(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$')`, `is_active boolean NOT NULL DEFAULT true`. Index `(category_id, id)` and a partial public-catalog index on `id WHERE is_active`. Products and categories are archived rather than deleted. |
| `inventory` | `product_id` PK/FK to `products` (`ON DELETE RESTRICT`), `quantity_on_hand integer NOT NULL CHECK (quantity_on_hand >= 0)`. Available stock is on-hand quantity less active reservation quantities. |
| `inventory_reservations` | One row per order: `order_id` FK to `orders` with `UNIQUE`, `status` in `Active`, `Converted`, `Released`, `expires_at timestamptz NOT NULL`, nullable `converted_at`, nullable `released_at`. An active reservation is not a stock deduction. |
| `inventory_reservation_items` | `reservation_id` FK to `inventory_reservations`, `product_id` FK to `products`, `quantity integer NOT NULL CHECK (quantity > 0)`, primary key `(reservation_id, product_id)`. |
| `inventory_movements` | `product_id` FK to `products`, nullable `order_id` FK to `orders`, nullable `actor_user_id` FK to `users`, `operation_key varchar(200) NOT NULL UNIQUE`, `quantity_delta integer NOT NULL CHECK (quantity_delta <> 0)`, `reason varchar(500) NOT NULL`, `movement_type` in `CheckoutDeduction`, `CancellationRestore`, `AdminAdjustment`, `ReturnRestock`, and `created_at`. Admin adjustments require an actor and non-empty reason. Add indexes `(product_id, created_at DESC)` and `(order_id)`; the unique operation key makes each order-driven stock transition idempotent. |

### Carts and addresses

| Table | Columns and constraints |
|---|---|
| `carts` | `user_id` FK to `users`, `status` in `Active`, `Converted`, `Abandoned`. A partial unique index on `user_id WHERE status = 'Active'` enforces at most one active cart per user. |
| `cart_items` | `cart_id` FK to `carts` with cascade delete, `product_id` FK to `products` (`ON DELETE RESTRICT`), `quantity integer NOT NULL CHECK (quantity > 0)`, composite primary key `(cart_id, product_id)`. Cart prices and totals are calculated from current server-side product prices; client prices are not persisted. |
| `addresses` | `user_id` FK to `users`, recipient and address fields (`recipient_name`, `line1`, optional `line2`, `city`, optional `region`, `postal_code`, `country_code`), all required fields `NOT NULL`. Index `(user_id, id)` supports ownership-scoped lookup. Orders copy these values as a snapshot; changing or deleting an address does not rewrite an order. |

### Checkout quotes and orders

| Table | Columns and constraints |
|---|---|
| `checkout_quotes` | `user_id` FK to `users`, `cart_id` FK to `carts`, `token_digest bytea NOT NULL UNIQUE`, `expires_at timestamptz NOT NULL`, nullable `claimed_at`. Only a digest of the opaque client token is stored. A quote is claimable only once and only before expiry. |
| `checkout_quote_items` | `quote_id` FK to `checkout_quotes` with cascade delete, `product_id` FK to `products`, `quantity integer NOT NULL CHECK (quantity > 0)`, `unit_price numeric(19,4) NOT NULL CHECK (unit_price > 0)`, `currency varchar(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$')`, composite primary key `(quote_id, product_id)`. These rows bind the quote to exact cart contents and prices. |
| `orders` | `user_id` FK to `users`, nullable `address_id` FK to `addresses` (`ON DELETE SET NULL`), nullable `checkout_quote_id` FK to `checkout_quotes` with `UNIQUE`, `status` in `PendingPayment`, `Paid`, `Processing`, `Shipped`, `Delivered`, `Cancelled`, `RefundPending`, `Refunded`, `currency varchar(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$')`, `subtotal numeric(19,4) NOT NULL CHECK (subtotal >= 0)`, `total numeric(19,4) NOT NULL CHECK (total >= 0)`, `checkout_expires_at timestamptz NOT NULL`, and copied delivery address fields. Index `(user_id, created_at DESC)` supports customer order history; index `(status, checkout_expires_at)` supports expiration processing. This MVP has no tax, shipping, or discount calculation, so `total = subtotal`; verify aggregate totals against order lines transactionally. |
| `order_items` | UUID `id` primary key, `order_id` FK to `orders` with cascade delete, nullable `product_id` FK to `products` (`ON DELETE SET NULL`), `product_name varchar(240) NOT NULL`, `sku varchar(64) NOT NULL`, `category_name varchar(160) NOT NULL`, `quantity integer NOT NULL CHECK (quantity > 0)`, `unit_price numeric(19,4) NOT NULL CHECK (unit_price > 0)`, `currency varchar(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$')`, `line_total numeric(19,4) NOT NULL CHECK (line_total >= 0)`, `UNIQUE (order_id, sku)`. `line_total = quantity * unit_price` is checked when inserting/updating; preserve all snapshot fields after checkout. |

The order must use one currency across all lines. Reject a mixed-currency cart at
checkout unless a future product requirement defines currency conversion. The order,
item snapshots, quote claim, reservation, and cart conversion are created atomically.
Claim a quote with a conditional update that checks owner, expiry, and unclaimed state;
create the order in that same transaction. A rollback must also roll back the claim.
The unique `orders.checkout_quote_id` ensures a quote cannot create multiple orders.

### Payments and webhooks

| Table | Columns and constraints |
|---|---|
| `payments` | One row per provider attempt: `order_id` FK to `orders`, `provider varchar(32) NOT NULL`, `status` in `Pending`, `Succeeded`, `Failed`, `Voided`, `RefundPending`, `Refunded`, `client_idempotency_key varchar(200) NOT NULL`, `provider_idempotency_key varchar(200) NOT NULL`, nullable `refund_idempotency_key varchar(200)`, nullable `provider_reference varchar(200)`, `amount numeric(19,4) NOT NULL CHECK (amount > 0)`, `currency varchar(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$')`, nullable `failure_code`, nullable `failure_message`. Unique `(order_id, client_idempotency_key)` and `(provider, provider_idempotency_key)`; unique partial index `(provider, provider_reference) WHERE provider_reference IS NOT NULL`; partial unique index `(order_id) WHERE status = 'Pending'` allows at most one pending attempt per order. Index `(order_id, created_at DESC)`. No raw card data is stored. |
| `webhook_events` | `provider varchar(32) NOT NULL`, `provider_event_id varchar(200) NOT NULL`, nullable `payment_id` FK to `payments`, `event_type varchar(120) NOT NULL`, `received_at timestamptz NOT NULL DEFAULT now()`, `processed_at timestamptz`, `processing_status` in `Received`, `Processed`, `Ignored`, `Failed`, and sanitized `payload jsonb`. Unique `(provider, provider_event_id)` makes callback processing idempotent. Index `(payment_id, received_at DESC)`; do not persist cardholder or secret credential data from payloads. |

Only one payment attempt may settle an order. Serialize callback processing with an
order/payment lock or equivalent conditional transition. Update the attempt, order,
reservation, and inventory movement atomically. Failed attempts remain historical;
retrying creates a new attempt with a new client key. Enforce state transitions in the
application transaction and keep database status checks as the allowed-value guard.

## Index, deletion, and transaction summary

- Unique and lookup indexes are listed with their owning tables. Add query-plan-driven
  indexes only when access patterns require them; avoid indexing every status column.
- Use restrictive deletes for catalog and identity records referenced by business
  history. Deactivate/archive catalog records and users. Cascades are limited to
  dependent cart/quote/order line records where deleting the parent is itself allowed.
- Checkout locks or atomically claims the quote, verifies current prices and available
  inventory, then writes the order snapshots, active reservation and reservation
  items, and converted cart in one transaction. Reject currency mismatch or stock
  shortage without partial writes.
- Payment success converts the active reservation into stock deductions exactly once.
  Cancellation or expiration releases a pending reservation exactly once. Paid-order
  cancellation restores deducted stock through one idempotent movement and starts a
  refund; refund completion follows provider confirmation.
- Application-managed timestamps should be set consistently in UTC. Database
  constraints remain the final guard for uniqueness, positive quantities/prices,
  non-negative on-hand stock, valid statuses, and currency-code shape.
