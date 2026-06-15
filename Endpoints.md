# StreamCircle.App WebApi — Endpoint Reference

Inventory of every HTTP endpoint exposed by `StreamCircle.App.WebApi`, grouped by endpoint-builder file. For each endpoint: route, auth, request shape, and example response payloads. Generated as a baseline for evaluating a standardized response envelope (see notes at the bottom).

> Conventions seen today:
> - Success responses are "naked" DTOs (no wrapper) returned via `TypedResults.Ok<T>` / `Created<T>` / `NoContent`.
> - Most validation/business-rule errors are `400 BadRequest` with either a **plain string** body or (since the upload-limits change) a structured `UploadErrorResponse { Code, Params }`.
> - Auth/permission failures are `401`/`402`/`403`/`404` with no body, or `ProblemDetails` (`TypedResults.Problem(...)`) for 402/429.
> - `ValidationFilter<T>` (FluentValidation-style) likely returns `ProblemDetails` with a `errors` dictionary for 400s — same as ASP.NET's default `ValidationProblem`.

---

## 1. Authentication — `/api/auth` (`AuthenticationEndpointBuilder.cs`)

### POST /api/auth/login — `Login`
- Auth: Anonymous (rate-limited: `"login"`)
- Filters: `ValidationFilter<LoginRequest>`
- Request `LoginRequest`:
```json
{ "emailAddress": "user@example.com", "password": "P@ssw0rd!" }
```
- 200 OK → `LoginResponse`:
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "refreshToken": "5f1d2c3a-8b4e-4a1a-9c2f-0e1d2c3a4b5c",
  "emailAddress": "user@example.com",
  "displayName": "Jane Doe",
  "expiresAt": "2026-06-14T18:30:00Z",
  "timeZoneId": "Europe/Amsterdam",
  "isAdmin": false
}
```
- 401 Unauthorized — empty body
- 429 → `ProblemDetails` (too many attempts)

### POST /api/auth/refresh — `RefreshToken`
- Auth: Anonymous · Filters: `ValidationFilter<RefreshRequest>`
- Request `RefreshRequest`:
```json
{ "refreshToken": "5f1d2c3a-8b4e-4a1a-9c2f-0e1d2c3a4b5c" }
```
- 200 OK → `LoginResponse` (same shape as above)
- 401 Unauthorized — empty body

### POST /api/auth/password-change — `PasswordChange`
- Auth: Authenticated · Filters: `ResolvedUserFilter`, `ValidationFilter<PasswordChangeRequest>`
- Request `PasswordChangeRequest`:
```json
{ "currentPassword": "OldPass1!", "newPassword": "NewPass2!" }
```
- 204 NoContent — empty body
- 400 BadRequest → plain string, e.g. `"Current password is incorrect."`
- 401 Unauthorized — empty body

### POST /api/auth/logout — `Logout`
- Auth: Anonymous
- Request `LogoutRequest` (optional body):
```json
{ "refreshToken": "5f1d2c3a-8b4e-4a1a-9c2f-0e1d2c3a4b5c" }
```
- 204 NoContent — empty body (always, even if token invalid)

### POST /api/auth/external-login — `ExternalLogin`
- Auth: Anonymous
- Request `ExternalLoginRequest`:
```json
{
  "provider": "google",
  "email": "user@example.com",
  "displayName": "Jane Doe",
  "avatarUrl": "https://lh3.googleusercontent.com/a/abc123",
  "lang": "en",
  "timeZoneId": "Europe/Amsterdam"
}
```
- 200 OK → `LoginResponse`
- 401 Unauthorized — empty body

### POST /api/auth/forgot-password — `ForgotPassword`
- Auth: Anonymous (rate-limited: `"forgot-password"`) · Filters: `ValidationFilter<ForgotPasswordRequest>`
- Request `ForgotPasswordRequest`:
```json
{ "emailAddress": "user@example.com" }
```
- 200 OK → plain string, e.g. `"If an account exists for that email, a reset link has been sent."`
- 429 → `ProblemDetails`

### POST /api/auth/reset-password — `ResetPassword`
- Auth: Anonymous · Filters: `ValidationFilter<ResetPasswordRequest>`
- Request `ResetPasswordRequest`:
```json
{ "token": "a1b2c3d4-...", "newPassword": "NewPass2!" }
```
- 204 NoContent — empty body
- 400 BadRequest → plain string, e.g. `"Reset token is invalid or expired."`

---

## 2. Contact — `/api/contact` (`ContactEndpointBuilder.cs`)

### POST /api/contact — `SubmitContact`
- Auth: Anonymous
- Request `ContactFormRequest`:
```json
{
  "firstName": "Jane",
  "lastName": "Doe",
  "email": "jane@example.com",
  "topic": "Support",
  "message": "I have a question about my event."
}
```
- 204 NoContent — empty body
- 400 BadRequest → plain string

---

## 3. Dashboard — `/api/dashboard` (`DashboardEndpointBuilder.cs`)

### GET /api/dashboard/stats — `GetDashboardStats`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `DashboardStatsResponse`:
```json
{
  "totalEvents": 12,
  "activeEvents": 3,
  "totalFiles": 482,
  "totalUploads": 482,
  "totalDownloads": 57
}
```
- 401 → `ProblemDetails`

### GET /api/dashboard/events — `GetDashboardRecentEvents`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `IReadOnlyList<DashboardEventItem>`:
```json
[
  {
    "id": "1f2e3d4c-5b6a-7980-1234-56789abcdef0",
    "name": "Summer Wedding",
    "dateTime": "2026-07-04T16:00:00Z",
    "fileCount": 128,
    "status": "Active",
    "shortUrl": "https://stream.app/r/Ab12Cd"
  }
]
```
- 401 → `ProblemDetails`

---

## 4. Events — `/api/events` (`EventEndpointBuilder.cs`)

### GET /api/events — `GetEvents`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Query: `page`, `size` (optional)
- 200 OK → `IReadOnlyList<EventListItem>`:
```json
[
  {
    "id": "1f2e3d4c-5b6a-7980-1234-56789abcdef0",
    "name": "Summer Wedding",
    "eventHeader": "Join us to celebrate!",
    "dateTime": "2026-07-04T16:00:00Z",
    "address": "123 Garden Ave, Amsterdam",
    "description": "Outdoor ceremony followed by reception.",
    "occasion": "Wedding",
    "status": "Active",
    "fileCount": 128,
    "canBeDeleted": false,
    "canBeEdited": true,
    "canBeCancelled": true,
    "canBeArchived": false,
    "hasCover": true,
    "isPaid": true
  }
]
```

### POST /api/events — `CreateEvent`
- Auth: Authenticated · Filters: `ResolvedUserFilter`, `ValidationFilter<CreateEventRequest>`
- Request `CreateEventRequest`:
```json
{
  "name": "Summer Wedding",
  "eventHeader": "Join us to celebrate!",
  "dateTime": "2026-07-04T16:00:00Z",
  "address": "123 Garden Ave, Amsterdam",
  "description": "Outdoor ceremony followed by reception.",
  "occasion": "Wedding"
}
```
- 201 Created → `EventListItem` (same shape as above, `Location` header set)
- 400 / 401

### GET /api/events/{id:guid} — `GetEventById`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventResponse`:
```json
{
  "id": "1f2e3d4c-5b6a-7980-1234-56789abcdef0",
  "name": "Summer Wedding",
  "eventHeader": "Join us to celebrate!",
  "dateTime": "2026-07-04T16:00:00Z",
  "address": "123 Garden Ave, Amsterdam",
  "description": "Outdoor ceremony followed by reception.",
  "occasion": "Wedding",
  "status": "Active",
  "fileCount": 128,
  "qrCodeBase64": "data:image/png;base64,iVBORw0KGgoAAAANS...",
  "contentUrl": "https://stream.app/upload/Ab12Cd",
  "coverImageBase64": "data:image/jpeg;base64,/9j/4AAQSkZJRg...",
  "canBeDeleted": false,
  "canBeEdited": true,
  "canBeCancelled": true,
  "canBeArchived": false
}
```
- 404 NotFound

### PUT /api/events/{id:guid} — `UpdateEvent`
- Auth: Authenticated · Filters: `ResolvedUserFilter`, `ValidationFilter<UpdateEventRequest>`
- Request `UpdateEventRequest` (same shape as `CreateEventRequest`)
- 200 OK → `EventListItem`
- 400 / 404

### DELETE /api/events/{id:guid} — `DeleteEvent`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 204 NoContent
- 400 / 404
- 409 Conflict → plain string, e.g. `"Event cannot be deleted while it has files."`

### GET /api/events/{id:guid}/stats — `GetEventStats`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventFileStats`:
```json
{
  "totalFiles": 128,
  "totalImages": 110,
  "totalVideos": 18,
  "totalSizeBytes": 4831838208,
  "totalDownloads": 57,
  "qrScanCount": 34
}
```
- 404 NotFound

### GET /api/events/{id:guid}/analytics — `GetEventAnalytics`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventAnalyticsResponse`:
```json
{
  "totalFiles": 128,
  "totalImages": 110,
  "totalVideos": 18,
  "totalSizeBytes": 4831838208,
  "totalDownloads": 57,
  "qrScanCount": 34,
  "dailyUploads": [
    { "date": "2026-07-04", "images": 80, "videos": 12 },
    { "date": "2026-07-05", "images": 30, "videos": 6 }
  ],
  "avgFileSizeBytes": 37748736,
  "largestFileSizeBytes": 524288000
}
```
- 404 NotFound

### POST /api/events/{id:guid}/cancel — `CancelEvent`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventListItem` (with `status: "Cancelled"`)
- 400 / 404

### POST /api/events/{id:guid}/archive — `ArchiveEvent`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventListItem` (with `status: "Archived"`)
- 400 / 404

### GET /api/events/{id:guid}/qr.png — `GetEventQrPng`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Query: `color` (optional)
- 200 OK → raw `image/png` bytes (no JSON)
- 404 NotFound

### POST /api/events/{id:guid}/cover — `UploadEventCover`
- Auth: Authenticated · Filters: `ResolvedUserFilter` (DisableAntiforgery)
- Request: multipart form, field `file`
- 204 NoContent
- 400 / 404

### POST /api/events/{id:guid}/ai-cover — `GenerateEventAiCover`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `AiCoverOptionsResponse`:
```json
{
  "cacheKey": "8a1f2e3d-4c5b-6a79-8012-34567890abcd",
  "options": [
    "data:image/jpeg;base64,/9j/4AAQSkZJRg...",
    "data:image/jpeg;base64,/9j/4AAQSkZJRg..."
  ]
}
```
- 404 NotFound

### POST /api/events/{id:guid}/ai-cover/apply — `ApplyEventAiCover`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `ApplyCoverRequest`:
```json
{ "cacheKey": "8a1f2e3d-4c5b-6a79-8012-34567890abcd", "index": 0 }
```
- 204 NoContent
- 400 / 404

### POST /api/events/{id:guid}/share-email — `ShareEventEmail`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `ShareEventEmailRequest`:
```json
{ "recipientEmail": "guest@example.com" }
```
- 204 NoContent
- 400 / 404

### GET /api/events/{id:guid}/cover-image — `ServeEventCoverImage`
- Auth: Anonymous
- 200 OK → raw `image/jpeg` or `image/png` bytes
- 404 NotFound

### GET /api/events/{id:guid}/poster — `GetEventPoster`
- Auth: Anonymous
- 200 OK → raw `image/png` bytes
- 404 NotFound

### GET /api/events/{id:guid}/public — `GetEventPublic`
- Auth: Anonymous
- 200 OK → `EventPublicInfo`:
```json
{
  "id": "1f2e3d4c-5b6a-7980-1234-56789abcdef0",
  "name": "Summer Wedding",
  "eventHeader": "Join us to celebrate!",
  "dateTime": "2026-07-04T16:00:00Z",
  "address": "123 Garden Ave, Amsterdam",
  "coverImageUrl": "data:image/jpeg;base64,/9j/4AAQSkZJRg...",
  "creatorLangCode": "nl",
  "isAcceptingUploads": true,
  "isPaid": true
}
```
- 404 NotFound

---

## 5. Gallery / Sharing — `/api/events/{eventId}/share`, `/api/gallery/{token}` (`GalleryEndpointBuilder.cs`)

### GET /api/events/{eventId:guid}/share
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `EventShareStatusResponse`:
```json
{
  "shareId": "9c8b7a6f-5e4d-3c2b-1a09-876543210fed",
  "hasActiveShare": true,
  "expiresAt": "2026-09-12T16:00:00Z",
  "createdAt": "2026-06-14T16:00:00Z"
}
```
- 404 NotFound

### POST /api/events/{eventId:guid}/share
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Query: `expiresInDays` (default `90`)
- 200 OK → `EventShareResponse`:
```json
{
  "shareId": "9c8b7a6f-5e4d-3c2b-1a09-876543210fed",
  "token": "Xy9aBcDe12345",
  "galleryUrl": "https://stream.app/gallery/Xy9aBcDe12345",
  "isActive": true,
  "createdAt": "2026-06-14T16:00:00Z",
  "expiresAt": "2026-09-12T16:00:00Z"
}
```
- 404 NotFound

### DELETE /api/events/{eventId:guid}/share
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 204 NoContent
- 404 NotFound

### GET /api/gallery/{token}
- Auth: Anonymous
- Query: `page`, `size`
- 200 OK → `GalleryResponse`:
```json
{
  "eventName": "Summer Wedding",
  "eventDescription": "Outdoor ceremony followed by reception.",
  "coverImageBase64": "data:image/jpeg;base64,/9j/4AAQSkZJRg...",
  "eventDate": "2026-07-04T16:00:00Z",
  "shareToken": "Xy9aBcDe12345",
  "totalFiles": 128,
  "page": 1,
  "pageSize": 20,
  "files": [
    {
      "id": "2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912",
      "originalName": "IMG_0001.jpg",
      "streamType": "Image",
      "fileSizeBytes": 4831838,
      "hasThumbnail": true,
      "fileUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912",
      "thumbnailUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912/thumbnail",
      "createdAt": "2026-07-04T17:32:11Z",
      "duplicateOfFileId": null
    }
  ]
}
```
- 404 NotFound

---

## 6. Files / Streams — `/api/events/{eventId}/files`, `/api/files`, guest endpoints (`StreamEndpointBuilder.cs`)

### POST /api/events/{eventId:guid}/files/upload — `UploadFile`
- Auth: Authenticated · Filters: `ResolvedUserFilter` (DisableAntiforgery)
- Request: multipart form, field `file`
- 201 Created → `FileItem`:
```json
{
  "id": "2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912",
  "originalName": "IMG_0001.jpg",
  "streamType": "Image",
  "fileSizeBytes": 4831838,
  "hasThumbnail": true,
  "fileUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912",
  "thumbnailUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912/thumbnail",
  "createdAt": "2026-06-14T17:32:11Z",
  "duplicateOfFileId": null
}
```
- 400 BadRequest →
  - plain string for non-file errors: `"Multipart expected."`, `"No file."`
  - `UploadErrorResponse` for limit/type errors:
  ```json
  { "code": "file_too_large", "params": { "maxBytes": "524288000" } }
  ```
  ```json
  { "code": "unsupported_file_type", "params": { "mime": "application/zip", "supported": "JPG, PNG, GIF, WEBP, HEIC, HEIF, MP4, MOV, MPEG, AVI, MKV, 3GP, 3G2, M4V, WMV" } }
  ```
- 404 NotFound

### POST /api/events/{eventId:guid}/files/presign — `PresignUpload`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `PresignRequest`:
```json
{ "fileName": "IMG_0002.heic", "contentType": "image/heic", "fileSizeBytes": 8388608 }
```
- 200 OK → `PresignResponse`:
```json
{
  "fileId": "3c4d5e6f-7081-92a3-b4c5-d6e7f8091203",
  "uploadUrl": "https://r2.example.com/bucket/...?X-Amz-Signature=...",
  "storedExtension": ".heic"
}
```
- 400 → `UploadErrorResponse` (same codes as above) · 404 NotFound

### POST /api/events/{eventId:guid}/files/{fileId:guid}/confirm — `ConfirmUpload`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `ConfirmUploadRequest`:
```json
{
  "fileName": "IMG_0002.heic",
  "contentType": "image/heic",
  "fileSizeBytes": 8388608,
  "storedExtension": ".heic",
  "subType": "banner"
}
```
- 201 Created → `FileItem`
- 400 → `UploadErrorResponse { code: "unsupported_file_type", ... }` · 404 NotFound

### GET /api/events/{eventId:guid}/files — `GetFiles`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Query: `page`, `size`
- 200 OK → `FilePageResponse`:
```json
{
  "items": [ /* FileItem[] — same shape as above */ ],
  "totalCount": 128,
  "page": 1,
  "pageSize": 20
}
```

### GET /api/events/{eventId:guid}/files/download.zip — `DownloadEventZip`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → streamed `application/zip` (no JSON)
- 404 NotFound

### DELETE /api/events/{eventId:guid}/files — `BulkDeleteFiles`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request body: `Guid[]`
```json
["2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912", "3c4d5e6f-7081-92a3-b4c5-d6e7f8091203"]
```
- 204 NoContent

### POST /api/events/{eventId:guid}/guest-upload — `GuestUploadFile`
- Auth: Anonymous (DisableAntiforgery)
- Request: multipart form, field `file`
- 201 Created → `FileItem`
- 400 BadRequest →
  - plain string: `"This event is no longer accepting uploads."`, `"This event has reached its upload limit of {n} files."`, `"Multipart expected."`, `"No file."`
  - `UploadErrorResponse` for limit/type errors (same as `UploadFile`)
- 402 PaymentRequired → `ProblemDetails` (localized title/detail via `UploadPaymentRequiredMessages`)
- 404 NotFound

### POST /api/events/{eventId:guid}/guest-presign — `GuestPresign`
- Auth: Anonymous
- Request `PresignRequest` (same shape as authenticated `Presign`)
- 200 OK → `PresignResponse`
- 400 → plain string or `UploadErrorResponse` · 402 → `ProblemDetails` · 404 NotFound

### POST /api/events/{eventId:guid}/guest-confirm/{fileId:guid} — `GuestConfirm`
- Auth: Anonymous
- Request `ConfirmUploadRequest`
- 201 Created → `FileItem`
- 400 → plain string or `UploadErrorResponse` · 402 → `ProblemDetails` · 404 NotFound

### GET /api/events/{eventId:guid}/live-feed — `LiveFeed`
- Auth: Anonymous
- 200 OK → `IReadOnlyList<FeedItem>`:
```json
[
  {
    "fileId": "2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912",
    "createdAt": "2026-06-14T17:32:11Z",
    "thumbnailUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912/thumbnail",
    "fileUrl": "/api/files/2b3c4d5e-6f70-8192-a3b4-c5d6e7f80912"
  }
]
```

### GET /api/files/{fileId:guid} — `ServeFile`
- Auth: Anonymous (permission checked in handler — event must be open or have an active share)
- 200 OK → streamed file bytes with range support, or `302 Redirect` to CDN URL
- 404 NotFound

### GET /api/files/{fileId:guid}/thumbnail — `ServeThumbnail`
- Auth: Anonymous (same permission check)
- 200 OK → `image/jpeg` bytes
- 404 NotFound

---

## 7. Payments — `/api/payments`, `/api/stripe` (`PaymentEndpointBuilder.cs`)

### POST /api/payments/checkout — `CreateCheckout`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `CreateCheckoutRequest`:
```json
{ "eventId": "1f2e3d4c-5b6a-7980-1234-56789abcdef0", "currency": "EUR", "langCode": "nl" }
```
- 200 OK → `CreateCheckoutResponse`:
```json
{
  "purchaseId": "4d5e6f70-8192-a3b4-c5d6-e7f809120334",
  "checkoutUrl": "https://checkout.stripe.com/c/pay/cs_test_..."
}
```
- 400 BadRequest → plain string

### GET /api/payments/purchase/{purchaseId:guid} — `GetPurchase`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `PurchaseResponse`:
```json
{
  "purchaseId": "4d5e6f70-8192-a3b4-c5d6-e7f809120334",
  "planId": "standard",
  "status": "Completed",
  "fileLimit": 500,
  "eventId": "1f2e3d4c-5b6a-7980-1234-56789abcdef0"
}
```
- 404 NotFound

### POST /api/stripe/webhook — `StripeWebhook`
- Auth: Anonymous (DisableAntiforgery, verified via Stripe signature header)
- Request: raw Stripe event JSON
- 200 OK — empty body
- 400 BadRequest — empty/plain text (signature or payload invalid)

---

## 8. Short URLs — `/api/short` (`ShortUrlEndpointBuilder.cs`)

### GET /api/short/{code} — `ResolveShortUrl`
- Auth: Anonymous
- 200 OK → `Guid` (the event ID, as a bare JSON string):
```json
"1f2e3d4c-5b6a-7980-1234-56789abcdef0"
```
- 404 NotFound

---

## 9. Users — `/api/users` (`UserEndpointBuilder.cs`)

### POST /api/users/register — `RegisterUser`
- Auth: Anonymous · Filters: `ValidationFilter<RegisterRequest>`
- Request `RegisterRequest`:
```json
{
  "emailAddress": "user@example.com",
  "password": "P@ssw0rd!",
  "firstName": "Jane",
  "lastName": "Doe",
  "langCode": "en",
  "authProvider": "local",
  "timeZoneId": "Europe/Amsterdam"
}
```
- 201 Created → `UserResponse`:
```json
{ "id": 42, "emailAddress": "user@example.com", "displayName": "Jane Doe" }
```
- 409 Conflict → plain string, e.g. `"An account with this email already exists."`
- 400 BadRequest

### GET /api/users/me — `GetCurrentUser`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `UserProfileResponse`:
```json
{
  "id": 42,
  "emailAddress": "user@example.com",
  "firstName": "Jane",
  "lastName": "Doe",
  "langCode": "en",
  "avatarBase64": "data:image/jpeg;base64,/9j/4AAQSkZJRg...",
  "hasPassword": true,
  "authProvider": "local",
  "timeZoneId": "Europe/Amsterdam"
}
```
- 401 Unauthorized

### PUT /api/users/me — `UpdateCurrentUser`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- Request `UserUpdateRequest`:
```json
{ "firstName": "Jane", "lastName": "Doe", "langCode": "nl", "timeZoneId": "Europe/Amsterdam" }
```
- 200 OK → `UserProfileResponse`
- 401 Unauthorized

### POST /api/users/me/avatar — `UploadAvatar`
- Auth: Authenticated · Filters: `ResolvedUserFilter` (DisableAntiforgery)
- Request: multipart form, field `file`
- 200 OK → `UserProfileResponse` (with updated `avatarBase64`)
- 400 BadRequest → plain string · 401 Unauthorized

### GET /api/users/me/export — `ExportUserData`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 200 OK → `application/json` file download (full data export, not the `UserProfileResponse` shape)
- 401 Unauthorized

### DELETE /api/users/me — `DeleteCurrentUser`
- Auth: Authenticated · Filters: `ResolvedUserFilter`
- 204 NoContent
- 401 Unauthorized

---

## Stats

- **Total endpoints:** 50 (33 authenticated, 17 anonymous)
- **Methods:** GET 21 · POST 21 · PUT 2 · DELETE 3 · PATCH 0
- **Response shapes today:** naked DTOs on success; a mix of empty bodies, plain-text strings, `ProblemDetails`, and (for uploads) `UploadErrorResponse { Code, Params }` on error — **no consistent envelope**.

---

## Notes toward a standardized response envelope

A wrapper like:
```json
{
  "data": { /* ... */ },
  "error": "file_too_large",
  "errorDescription": "File is too large. Maximum allowed size: 500 MB.",
  "requestStartTime": "2026-06-14T17:32:10.120Z",
  "requestFinishTime": "2026-06-14T17:32:11.340Z"
}
```
would be a **breaking change** for every consumer (WebApp's `EventApiClient`, `upload.js`, mobile clients if any) since today's responses are unwrapped DTOs, raw bytes/streams (QR PNGs, ZIP downloads, thumbnails), and a `Guid`/string in a couple of spots. Worth discussing before committing:
- **Scope**: apply only to JSON endpoints (not file/stream endpoints), and only to new/changed endpoints first, or do a coordinated big-bang rewrite + client update?
- **Timing fields**: `RequestStartTime`/`RequestFinishTime` are usually better as response headers (`Server-Timing`) or middleware-emitted logs than JSON body fields, since they bloat every payload and most clients never read them.
- **Error shape**: the `UploadErrorResponse { Code, Params }` pattern just introduced for uploads is a good fit for an `error`/`errorDescription`-style field — could be generalized as the `error` part of an envelope rather than introducing a second error format.
- **Migration path**: introducing `ApiResponse<T>` as a result-wrapping convention in new endpoints, with a middleware/filter that wraps `TypedResults` automatically, would avoid touching every handler at once.
