# Athathi: card payments with Paymob (cards only)

## 1) Keys (never commit them)
Development:
```
cd src/Athathi
dotnet user-secrets set "Payments:Paymob:ApiKey" "<Paymob API key>"
dotnet user-secrets set "Payments:Paymob:HmacSecret" "<Paymob HMAC secret>"
dotnet user-secrets set "Payments:Paymob:CardIntegrationId" "<ONLINE CARD integration id>"
dotnet user-secrets set "Payments:Paymob:IframeId" "<iframe id>"
```
Production: environment variables `Payments__Paymob__ApiKey`, `Payments__Paymob__HmacSecret`, `Payments__Paymob__CardIntegrationId`, `Payments__Paymob__IframeId`.
Outside Development the application refuses to start if one of the four is missing (fail fast).
`CardIntegrationId` replaces the old `IntegrationId` setting; the old name is still read.

## 2) Paymob dashboard
| Setting | Value |
|---|---|
| Integration | ONLINE CARD only (do not enable wallets / kiosk / cash) |
| Transaction processed callback | `https://<your-domain>/Payments/Webhook` |
| Transaction response callback | `https://<your-domain>/Payments/Return` |

The webhook answers 200 (applied / duplicate / ignored), 401 (bad HMAC), 500 (temporary: Paymob retries).
A callback from any integration other than `CardIntegrationId` is rejected.

## 3) Database
`Payment.GatewayTransactionId` is no longer UNIQUE (one checkout with several vendors = one card charge = one transaction
shared by its payments). Create the migration and READ the SQL before applying it:
```
dotnet ef migrations add GroupedCardPayments --project src/Athathi
dotnet ef migrations script --project src/Athathi --idempotent
```
Old demo rows: `UPDATE Payments SET PaymentMethod = 'Card' WHERE PaymentMethod IN ('Wallet','Cash');`
(Wallet / Cash no longer exist in the enum, and EF cannot read them.)

## 4) How a payment flows
1. Checkout: 1 transaction creates one Order per vendor (+ items snapshot), holds the stock (15 min) and creates `Payment = Pending`.
2. `StartPaymentAsync` registers ONE Paymob order for the whole checkout (`merchant_order_id = {groupId:N}-{attempt}`),
   asks for a payment key bound to the CARD integration, and redirects to the Paymob iframe page.
3. Paymob calls `/Payments/Webhook`. `PaymentService.HandleCallbackAsync`, in one database transaction:
   - inserts `PaymentWebhookEvent` (GatewayEventId is UNIQUE: the same event is applied once),
   - checks amount and currency against what we asked the customer to pay,
   - success: payment `Successful`, hold `Confirmed`, order `Confirmed` + `OrderStatusHistory`;
   - failure: payment `Failed`, hold released (quantity returns to stock), order `Cancelled`.
4. A background job cancels unpaid orders when the hold ends and returns the quantity.
5. Late payment (after the hold ended): the pieces are taken again if still in stock; otherwise the order stays cancelled and the
   money is refunded automatically. A second charge for an already paid order is refunded too.
6. Refund (return approved): `RefundService` -> Paymob (partial or full). On success the vendor payout is recalculated
   (`RecalculateAfterRefundAsync`), so the vendor is never paid for money returned to the customer.
   A refund whose outcome is unknown stays `Processing` and is NEVER re-sent blindly (Paymob refunds are not idempotent).

## 5) Development without keys
With no keys, in Development only, the payment page shows "Simulate a successful payment". It sends a fake callback through the
same code path as Paymob. In any other environment the button does not exist and `/Payments/Simulate` answers 404.
