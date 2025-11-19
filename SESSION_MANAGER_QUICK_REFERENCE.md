# SessionManager Quick Reference

## Properties Available

### Timer
```csharp
SessionManager.RemainingTime  // TimeSpan
SessionManager.IsTimerExpired         // bool
SessionManager.SessionStartTime       // DateTime
```

### Payment
```csharp
SessionManager.OrderId                // string?
SessionManager.VoucherCode        // string?
SessionManager.OriginalPrice   // decimal
SessionManager.DiscountAmount         // decimal
SessionManager.FinalPrice   // decimal
SessionManager.PrintQuantity          // int
```

### Frame
```csharp
SessionManager.SelectedFrameName      // string?
SessionManager.SelectedFrameCategory  // string?
SessionManager.SelectedFramePath   // string?
SessionManager.FramesUsed     // List<string>
```

### Photos
```csharp
SessionManager.SessionFolderPath   // string?
SessionManager.FinalImagePath     // string?
```

### Sharing
```csharp
SessionManager.GoogleDriveUrl         // string?
SessionManager.RecipientEmail         // string?
```

## Methods

```csharp
// Timer control
SessionManager.StartSessionTimer()    // Start 5-minute timer
SessionManager.StopSessionTimer()     // Stop timer
SessionManager.ResetSessionTimer()    // Reset timer to 00:00
SessionManager.GetRemainingTime()     // Get current time left

// Session management
SessionManager.ResetSessionData()     // Clear ALL session data
SessionManager.PrintSessionState()    // Debug: print all data
```

## Common Patterns

### Store Data
```csharp
SessionManager.PropertyName = value;
```

### Read Data
```csharp
var data = SessionManager.PropertyName;
```

### Check Status
```csharp
if (SessionManager.IsTimerExpired) { ... }
```

### Reset Everything
```csharp
SessionManager.ResetSessionData();
```

### Debug Current State
```csharp
SessionManager.PrintSessionState();
```

## Where Data is Set

| Property | Set In View | When |
|----------|-------------|------|
| PrintQuantity | PrintingAmount | User selects quantity |
| VoucherCode | PaymentView | Constructor (from voucher page) |
| OrderId | PaymentView | After QRIS generated |
| OriginalPrice | PaymentView | After QRIS generated |
| DiscountAmount | PaymentView | After QRIS generated |
| FinalPrice | PaymentView | After QRIS generated |
| SelectedFrameName | SelectFrameView | Frame selected |
| SelectedFrameCategory | SelectFrameView | Frame selected |
| SelectedFramePath | SelectFrameView | Frame selected |
| FramesUsed | SelectFrameView | Frame selected |
| SessionFolderPath | PhotoSessionView | Photos saved |
| FinalImagePath | PhotoSessionView | Final image created |
| GoogleDriveUrl | QRCodeDownloadView | After upload |
| RecipientEmail | QRCodeDownloadView | Email sent |

## Where Data is Used

| Property | Used In View | Purpose |
|----------|-------------|---------|
| PrintQuantity | SendAndPrintView | Number of copies to print |
| IsTimerExpired | SendAndPrintView | Hide back button if expired |
| OrderId | QRCodeDownloadView | Track upload to backend |
| FramesUsed | QRCodeDownloadView | Record in database |
| All Data | Debugging | Print complete session state |
