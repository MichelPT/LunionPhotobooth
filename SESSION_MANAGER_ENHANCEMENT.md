# SessionManager Enhancement Documentation

## Overview
The SessionManager has been significantly enhanced to track all session data throughout the entire photobooth workflow, from frame selection to final photo delivery.

## New Properties Added

### Timer & Session Control
- `IsTimerExpired` - Boolean flag indicating if 5-minute timer has expired
- `SessionStartTime` - DateTime when session timer was started

### Payment Information
- `OrderId` - Unique order ID from payment system (QRIS transaction)
- `VoucherCode` - Voucher code used for discount (if any)
- `OriginalPrice` - Original price before discount (decimal)
- `DiscountAmount` - Amount discounted from original price (decimal)
- `FinalPrice` - Final price after discount (decimal)

### Frame Selection
- `SelectedFrameName` - Name of the selected frame
- `SelectedFrameCategory` - Category of the selected frame
- `SelectedFramePath` - File path to the selected frame image
- `FramesUsed` - List<string> of all frames used in session

### Photo Session Data
- `SessionFolderPath` - Path to folder containing session photos
- `FinalImagePath` - Path to the final composite image with frame
- `PrintQuantity` - Number of copies to print (1-10)

### Upload & Sharing
- `GoogleDriveUrl` - Shareable URL to Google Drive folder
- `RecipientEmail` - Email address photos were sent to (if applicable)

## New Methods Added

### `ResetSessionData()`
Resets ALL session data to default values. Called when returning to IdleView or starting fresh session.

### `PrintSessionState()`
Prints complete session state to console for debugging.

## Data Flow Across Views

### 1. IdleView → Resets all session data
### 2. VoucherPage → Stores voucher code
### 3. PrintingAmount → Stores print quantity
### 4. PaymentView → Stores order ID, prices, voucher
### 5. SelectFrameView → Stores frame selection
### 6. PhotoSessionView → Stores session folder and final image path
### 7. QRCodeDownloadView → Stores Google Drive URL and email

## Complete Session Lifecycle

```
IdleView (Reset) → VoucherPage → PrintingAmount → PaymentView
  → SelectFrameView → PhotoSessionView → EditView
  → SendAndPrintView → QRCodeDownloadView → IdleView (Reset)
```

## Usage Examples

### Check if Timer Expired
```csharp
if (SessionManager.IsTimerExpired)
{
    BackButton.Visibility = Visibility.Collapsed;
}
```

### Get Current Session Data
```csharp
decimal totalPrice = SessionManager.FinalPrice;
string orderRef = SessionManager.OrderId ?? "UNKNOWN";
int copies = SessionManager.PrintQuantity;
```

### Debug Session State
```csharp
SessionManager.PrintSessionState();
```

### Reset for New Session
```csharp
SessionManager.ResetSessionData();
```

## Benefits

1. **Centralized Data Management** - Single source of truth
2. **Database Integration Ready** - All data tracked for backend
3. **Debugging Support** - PrintSessionState() for troubleshooting
4. **Timer Expiration Handling** - Prevents session extension
5. **Clean Session Reset** - No data leakage between customers

## Testing Checklist

- [ ] Session data resets when IdleView loads
- [ ] All data stored correctly through workflow
- [ ] PrintSessionState() shows complete data
- [ ] ResetSessionData() clears everything
- [ ] No data persists between sessions
