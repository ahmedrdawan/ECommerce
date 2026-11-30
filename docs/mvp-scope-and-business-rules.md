# MVP Scope and Business Rules

This document defines the E-Commerce MVP before implementation. It is the source of
truth for roles, workflows, domain rules, and permitted state transitions.

## Roles and authorization

| Role | Allowed scope |
|---|---|
| Customer | Register, sign in, manage owned addresses, browse the public catalog, manage one cart, checkout, and view owned orders |
| Admin | Perform all Customer capabilities for an active account plus manage categories, products, stock, and order status |
| Anonymous | Register, sign in, and browse public catalog data |

Public registration creates a Customer account only. Admin assignment is restricted
to an existing authorized administrative process. Every cart, address, and order
operation must verify ownership, and every category/product management operation
must require the Admin role. Only an already-provisioned account carrying the Admin
role may enter the Admin sign-in workflow below.

## User workflows

### Workflow overview

```mermaid
flowchart LR
    A[Anonymous] --> B[Register or sign in]
    B --> C[Customer]
    C --> D[Browse catalog]
    D --> E[Manage cart]
    E --> F[Checkout]
    F --> G[Payment]
    G --> H[Order history]
    L[Provisioned Admin account] --> M[Admin sign-in]
    M --> N[Manage catalog and stock]
    N --> O[Process orders and refunds]
```

### Customer

1. Register or sign in.
2. Browse active categories and products.
3. Add, update, or remove cart items.
4. Add or select a delivery address.
5. Checkout, which revalidates prices and stock and creates an order.
6. Complete or fail payment through the configured sandbox provider.
7. Review order history and order details.
8. Request cancellation only while the order is in an allowed state.

```mermaid
flowchart TD
    A[Register or sign in] --> B[Browse catalog]
    B --> C[Manage cart]
    C --> D[Select delivery address]
    D --> E[Checkout]
    E -->|Stock valid and prices unchanged| F[PendingPayment order]
    E -->|Stock invalid| C
    E -->|Price changed| P[Return price-changed response]
    P --> Q[Customer reviews revised total]
    Q -->|Explicitly reconfirm| F
    Q -->|Cancel or edit cart| C
    F --> G[Submit payment]
    G -->|Succeeded| H[Paid order; reserve converted to stock deduction]
    G -->|Failed| I[Payment Failed; order remains PendingPayment]
    I -->|Retry within 30 minutes| G
    G -->|Abandoned or 30-minute timeout| J0[Cancel order and release reservation]
    F -->|Cancel before payment succeeds| K0[Cancel PendingPayment order and release reservation]
    H --> J[View order history]
    H -->|Paid or Processing| K[Request cancellation]
    K --> M[Cancel, restore deducted stock, and initiate refund]
```

### Admin

1. Sign in with an Admin account.
2. Create, update, or archive categories and products.
3. Adjust stock with an auditable reason.
4. Review orders and advance them only through an allowed transition.
5. Process cancellations and refunds according to the documented policy.

```mermaid
flowchart TD
    A[Admin sign-in] --> B[Manage categories]
    A --> C[Manage products]
    A --> D[Adjust stock]
    A --> E[Review orders]
    D --> F[Create audit record]
    E --> G[Advance allowed order state]
    E --> H[Process cancellation or refund]
    G --> I[Update order]
    H --> J[Restore stock and coordinate refund]
```

## Product and category rules

- A category must have a unique, non-empty name and may be active or inactive.
- A product must have a unique SKU, a non-empty name, a category, and a price greater
  than zero.
- Products and categories are deactivated/archiveable rather than hard-deleted.
- Inactive categories and archived products are excluded from public catalog results.
- Existing order items retain the name, SKU, price, and category snapshot at purchase
  time even if catalog data later changes.
- Public catalog reads include only active categories and products.

## Cart behavior

- A Customer has one persisted active cart.
- Adding an item requires a positive integer quantity and an active product.
- Adding the same product to the cart increments the existing quantity.
- The server calculates line totals and the cart total; client-supplied prices are ignored.
- Adding or updating a cart item does not reserve or deduct stock.
- Cart contents are revalidated at checkout. A missing, inactive, changed, or
  insufficient-stock item blocks checkout until the Customer resolves it.
- Revalidation reserves quantities atomically for `PendingPayment` orders.
- A checkout is rejected if any cart line differs from the current server price.
  The API returns a clear price-changed response containing the item and its previous
  and current price, revised totals, and an opaque `priceQuoteToken` issued by the
  server. The token expires 10 minutes after issuance. Checkout must not create an
  order or payment automatically.
- After a price change, the Customer must review the revised line totals and total,
  then explicitly reconfirm by sending that token in the next checkout request. The
  token binds the authenticated Customer, cart contents (product IDs and quantities),
  and the exact quoted unit prices. Sending it confirms only those prices for that cart.
- In one transaction, the server must atomically claim the token (for example, a
  conditional update from unused to claimed, or an equivalent locking strategy) and
  verify that it is valid, unexpired, belongs to the Customer and current cart, and
  that the cart still matches its quoted contents. Only one concurrent request may
  successfully claim a token. The database must also enforce that a token can be linked
  to at most one successfully created order.
- In that same transaction, the server checks that every current server price still
  equals the quoted price and that all requested stock is available. It creates the
  order with those price snapshots, reserves stock, and consumes the token together
  only if all checks succeed. Any failed validation or order/reservation operation
  rolls back the token claim, leaving the token unconsumed. A concurrent request that
  loses the claim must fail without creating an order or reservation.
- If the cart changed, a quote expired, a price no longer matches, or stock is
  insufficient, checkout fails without creating an order or reservation. A changed
  price requires a fresh quote and explicit confirmation; an old token never confirms
  a different price. The token is consumed only when the checkout transaction commits
  successfully.
- Clearing or removing an item creates no inventory movement.

## Order and payment states

### Order states

| State | Meaning |
|---|---|
| PendingPayment | Order created and awaiting payment; its quantities are reserved |
| Paid | Payment succeeded and funds are available for fulfillment |
| Processing | Admin is preparing or dispatching the order |
| Shipped | Order has been handed to the shipping provider |
| Delivered | Delivery has been confirmed |
| Cancelled | `PendingPayment` order cancelled before payment success commits; its reservation is released |
| RefundPending | A paid order cancellation or approved post-shipment refund is awaiting provider confirmation |
| Refunded | Provider confirmed the refund for a paid order |

### Payment-attempt states

Each provider submission is a separate payment-attempt record associated with its
order. Record its client and provider idempotency keys, provider reference, status,
creation and update timestamps, and failure details when an attempt fails. A retry
creates a new attempt for the same order; it does not reset or overwrite an earlier
attempt.

| State | Meaning |
|---|---|
| Pending | No final provider result has been received |
| Succeeded | Provider confirmed payment |
| Failed | Provider rejected or could not complete payment |
| Voided | Provider confirmed an uncaptured attempt was cancelled |
| RefundPending | Refund initiated but not yet confirmed |
| Refunded | Provider confirmed refund |

Allowed transitions:

```text
Order:
PendingPayment -> Paid -> Processing -> Shipped -> Delivered
PendingPayment -> Cancelled
Paid -> Processing
Paid -> RefundPending
Processing -> RefundPending
Shipped -> RefundPending -> Refunded
RefundPending -> Refunded

Payment:
Pending -> Succeeded
Pending -> Failed
Pending -> Voided
Succeeded -> RefundPending -> Refunded
Failed -> [*]
Voided -> [*]
```

```mermaid
stateDiagram-v2
    [*] --> PendingPayment
    PendingPayment --> Paid
    PendingPayment --> Cancelled
    Paid --> Processing
    Paid --> RefundPending
    Processing --> Shipped
    Processing --> RefundPending
    Shipped --> Delivered
    Shipped --> RefundPending
    RefundPending --> Refunded
    Cancelled --> [*]
    Delivered --> [*]
    Refunded --> [*]
```

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Succeeded
    Pending --> Failed
    Pending --> Voided
    Succeeded --> RefundPending
    RefundPending --> Refunded
    Failed --> [*]
    Voided --> [*]
    Refunded --> [*]
```

These payment transitions apply to one attempt. `Failed` is terminal for that record;
retrying creates a new `Pending` attempt linked to the existing order and reservation.
`Voided` means the provider confirmed that an uncaptured attempt was cancelled. A
captured payment must use the refund transitions instead.

### Payment retry and callback idempotency

- Each customer retry request carries an idempotency key scoped to the order. Repeating
  the same key returns the existing attempt. The server atomically enforces at most one
  `Pending` attempt per order; a concurrent retry while one is pending returns that
  attempt instead of creating another. After an attempt becomes `Failed`, a retry with
  a new key may create a new attempt.
- Each attempt uses the same provider idempotency key for every submission retry, so
  a network timeout cannot create a second provider charge for that attempt.
- Store provider event IDs and provider payment references with uniqueness constraints.
  Process each callback while locking or transactionally claiming its attempt and order.
  A repeated event ID, or a success transition already applied to that payment reference,
  is an idempotent no-op. Only one attempt may settle an order: its success transition,
  the order transition to `Paid`, and reservation-to-stock conversion occur atomically.
- A success for another attempt after the order is already paid or cancelled must be
  voided or refunded exactly once; it must not cause another order transition or stock
  deduction. Refund submissions also use a stable provider idempotency key, and duplicate
  refund requests or confirmations must not cause a second refund or stock restoration.

No other direct transition is allowed. Terminal states (`Delivered`, `Cancelled`,
and `Refunded`) do not move to an earlier state. State changes must be atomic,
idempotent, and auditable.

## Cancellation and refund rules

- Customers may request cancellation while an order is `PendingPayment`, `Paid`, or
  `Processing`.
- An order that is `Shipped`, `Delivered`, `Cancelled`, or `Refunded` cannot be
  cancelled through the Customer workflow.
- Cancelling `PendingPayment` does not create a refund. It releases every quantity
  reserved for that order exactly once; no stock is deducted at this point.
- Cancellation/expiration and provider payment success must be serialized as atomic
  order, payment, and inventory transitions; the first committed transition wins.
  If cancellation commits first, the order stays `Cancelled`, its reservation is
  released, and no new payment retry is accepted. A later provider success must not
  reopen the order or deduct stock. An uncaptured attempt is voided; a captured late
  payment is refunded through that attempt's `RefundPending` and `Refunded` states
  while the order remains `Cancelled`. If payment success commits first, the order
  becomes `Paid`, its reservation converts to a stock deduction, and a subsequent
  cancellation follows the paid-order refund path.
- Abandoning or expiring a `PendingPayment` order releases its reservation exactly
  once. It must not reduce available stock.
- Cancelling `Paid` or `Processing` transitions the order and its successful payment
  attempt to `RefundPending`, restores the deducted inventory exactly once, and
  initiates a refund. The order and attempt transition to `Refunded` only after the
  provider confirms the refund; they do not transition to `Cancelled`.
- A failed payment attempt leaves the order in `PendingPayment` and keeps the inventory
  reservation active. The Customer may submit another payment attempt for the same order
  within 30 minutes of checkout.
- Each payment retry creates a new `Pending` attempt for the same order; provider
  failures do not create a new order, reservation, or stock deduction.
- If the Customer cancels, abandons the order, or 30 minutes elapse after checkout,
  the order becomes `Cancelled` and its reservation is released exactly once. Abandonment
  and timeout must not create a refund or deduct stock.
- A refund is not marked complete until the payment provider confirms it.
- A cancelled order may not receive a second refund or a second inventory restoration.
- When a post-payment return is refunded, inventory is restored exactly once only after
  the refund policy determines that the item is returned/restocked. Refund confirmation
  alone does not authorize a restock.
- Administrative refund decisions are restricted to Admin users and must include
  evidence or a reason in audit logs.

## Inventory policy

- Stock is a non-negative integer tracked per active product.
- Checkout atomically reserves quantities; it does not physically deduct stock.
  Available stock is total stock minus all active reservations.
- Successful payment atomically converts that order's reservation into a stock
  deduction. This single transition prevents overselling and makes fulfillment stock
  consistent with the paid order.
- Cancelled or expired `PendingPayment` orders release the reservation exactly once.
  They must not additionally deduct stock.
- A provider payment failure is not an expiration or cancellation. It leaves the order
  in `PendingPayment` and keeps the reservation active for the remaining 30-minute
  checkout window. Retries use the existing order and reservation.
- If any item fails stock validation, the entire checkout transaction rolls back:
  no order, no reservation, and no cart mutation.
- A price mismatch is a checkout validation failure. It returns a price-changed
  response, creates no order or reservation, and requires a separate explicit
  reconfirmation request before checkout may proceed.
- On successful checkout, the order records its purchased quantity and price snapshot
  while the corresponding stock quantities remain reserved.
- Stock is deducted once when payment succeeds. It is restored exactly once when a
  paid or processing order is cancelled.
- Restoring stock after a refund or cancellation must be idempotent and transaction-safe.
- Admin manual adjustments are permitted only with a non-empty reason and an audit record.

## Non-goals

The MVP does not include:

- Marketplace or multi-seller management.
- Guest checkout or cross-device anonymous carts.
- Real card processing or storage of raw card details.
- Shipping-rate calculation, carrier integration, tax calculation, or invoice generation.
- Promotions, coupons, gift cards, loyalty points, or subscription products.
- Wishlist, product reviews, recommendations, or marketplace ratings.
- Internal chat, notifications, or fulfillment-provider automation.
- Multiple payment providers or partial refund calculation policies beyond provider
  sandbox support.

## Acceptance checklist

- [ ] Customer, Admin, and Anonymous responsibilities are explicit.
- [ ] Customer and Admin workflows are documented.
- [ ] Product, category, and cart rules are documented.
- [ ] Order and payment states and allowed transitions are documented.
- [ ] Cancellation, refund, and inventory behavior is documented.
- [ ] MVP non-goals are explicit.
