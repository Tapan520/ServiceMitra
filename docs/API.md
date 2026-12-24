# API Reference (Mobile + Webhook)

Base URL: same host as web app.

## Mobile APIs

### `GET /api/mobile/customers`
Returns list of customers.

### `POST /api/mobile/customers`
Create customer.

Request body:

```json
{
  "fullName": "Rahul Sharma",
  "phoneNumber": "9876543210",
  "whatsAppNumber": "919876543210",
  "email": "rahul@example.com",
  "serviceType": "Car Service"
}
```

### `GET /api/mobile/invoices`
Returns recent invoices.

### `POST /api/mobile/invoices`
Create invoice, schedule reminder, optionally send bill now.

Request body:

```json
{
  "customerId": 1,
  "billNumber": "INV-1002",
  "amount": 1500,
  "serviceDate": "2026-01-10",
  "nextServiceDate": "2026-07-10",
  "reminderDaysBefore": 7,
  "reminderChannel": "whatsapp",
  "sendBillNow": true,
  "billChannel": "whatsapp",
  "billMessage": "",
  "notes": "Oil change"
}
```

`reminderChannel` / `billChannel` allowed values:

- `whatsapp`
- `email`
- `sms`

### `GET /api/mobile/orders`
Returns service orders.

### `POST /api/mobile/orders`
Create service order.

```json
{
  "customerId": 1,
  "orderNumber": "SO-1002",
  "serviceTitle": "AC Service",
  "assetType": "AC",
  "assetIdentifier": "Daikin FTKM35",
  "scheduledDate": "2026-01-12",
  "notes": "Morning slot"
}
```

### `PATCH /api/mobile/orders/{orderId}/stage`
Update stage (1..7).

```json
{
  "stageNo": 4,
  "remarks": "Work started"
}
```

### `POST /api/mobile/greetings/send`
Send greeting message via chosen channel.

```json
{
  "customerId": 1,
  "channel": "email",
  "subject": "Happy New Year",
  "message": "Wishing you a great year ahead"
}
```

## WhatsApp Webhook

### `GET /api/webhooks/whatsapp`
Used by Meta for webhook verification.

Requires token match with `WhatsAppCloud:WebhookVerifyToken`.

### `POST /api/webhooks/whatsapp`
Receives WhatsApp events payload.

Current behavior: logs payload and returns success response.
