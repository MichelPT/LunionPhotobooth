# UI Freeze Fix - PrintingAmount to PaymentView Navigation

## Problem
When clicking "Next" button in PrintingAmount view, the application freezes and becomes unresponsive during navigation to PaymentView.

## Root Causes Identified

### 1. **Blocking HTTP Request**
- PaymentView's `Page_Loaded` event makes an HTTP POST request to generate QRIS payment
- If backend is slow or not responding, the UI thread waits indefinitely
- No timeout was set on the HttpClient

### 2. **No Loading State During Navigation**
- Loading indicator wasn't guaranteed to show immediately
- User sees frozen screen while waiting for backend response

### 3. **Poor Error Handling**
- No timeout handling
- Network errors weren't caught properly
- No user feedback if backend is down

## Solutions Implemented

### 1. Added HTTP Timeout (PaymentView.xaml.cs)
```csharp
private static readonly HttpClient client = new HttpClient 
{ 
    Timeout = TimeSpan.FromSeconds(15) // 15 second timeout
};
```

**Effect:** Prevents infinite waiting if backend is unresponsive

### 2. Improved Page_Loaded Error Handling
```csharp
private async void Page_Loaded(object sender, RoutedEventArgs e)
{
    // Ensure loading indicator is visible immediately
    Dispatcher.Invoke(() =>
  {
        if (QrLoadingIndicator != null)
            QrLoadingIndicator.Visibility = Visibility.Visible;
  // ... hide other elements
    });

    try
    {
        await GenerateAndDisplayQris();
        StartPaymentStatusPolling();
    }
    catch (Exception ex)
 {
        // Show error message and navigate back
        MessageBox.Show(...);
        if (NavigationService != null && NavigationService.CanGoBack)
  {
      NavigationService.GoBack();
        }
    }
}
```

**Effect:** 
- Loading indicator shows immediately
- Errors are caught and displayed
- User can return to previous page on failure

### 3. Specific Exception Handling in GenerateAndDisplayQris
```csharp
catch (TaskCanceledException ex)
{
    // Handle timeout
    throw new Exception("Request timed out. The backend server may be slow...");
}
catch (HttpRequestException ex)
{
    // Handle network errors
 throw new Exception($"Network error: {ex.Message}. Check if backend is running...");
}
catch (Exception ex)
{
    // Handle other errors
    throw;
}
```

**Effect:** 
- Timeout errors clearly identified
- Network issues have helpful messages
- All errors include troubleshooting hints

### 4. Prevent Double-Clicks in PrintingAmount
```csharp
private void NextButton_Click(object sender, RoutedEventArgs e)
{
    try
    {
    // Disable button immediately
        NextButton.IsEnabled = false;
  NextButton.Opacity = 0.5;

        // ... navigate
    }
    catch (Exception ex)
    {
        // Re-enable on error
NextButton.IsEnabled = true;
  NextButton.Opacity = 1.0;
    }
}
```

**Effect:** Prevents multiple navigation attempts

### 5. Added Detailed Console Logging
```csharp
Console.WriteLine("⏳ Sending request to backend...");
var response = await client.PostAsync(backendUrl, null);
Console.WriteLine($"✓ Response received: {response.StatusCode}");
```

**Effect:** Easy to track where freeze occurs

## Testing Scenarios

### Scenario 1: Backend Running Normally
✅ **Expected:**
1. Click Next → Button disables
2. Navigate to PaymentView
3. Loading spinner shows
4. QR code generates in < 2 seconds
5. QR code and price display

### Scenario 2: Backend Slow (5-10 seconds)
✅ **Expected:**
1. Click Next → Button disables
2. Navigate to PaymentView
3. Loading spinner shows for 5-10 seconds
4. QR code eventually displays
5. No freeze, UI remains responsive

### Scenario 3: Backend Down/Not Running
✅ **Expected:**
1. Click Next → Button disables
2. Navigate to PaymentView
3. Loading spinner shows
4. After 15 seconds: Timeout error message
5. Message: "Request timed out. The backend server may be slow or not responding."
6. Navigate back to PrintingAmount
7. Next button re-enables

### Scenario 4: Network Error
✅ **Expected:**
1. Click Next → Button disables
2. Navigate to PaymentView
3. Loading spinner shows briefly
4. Error message: "Network error: ... Check if backend is running at http://localhost:5000"
5. Navigate back to PrintingAmount

## Console Output Example

### Normal Flow:
```
🚀 Navigating to payment: Quantity=2, FinalPrice=70000
=== PaymentView Constructor ===
Number of Photos: 2
Voucher Code: None
=== Page_Loaded Started ===
--- GenerateAndDisplayQris ---
🔗 Request URL: http://localhost:5000/api/payment/qris?quantity=2
⏳ Sending request to backend...
✓ Response received: OK
📦 Backend Response: {...}
📋 Order ID: QRIS-1234567890
💰 Backend Original Price: Rp 70,000
✅ Backend Final Price: Rp 70,000
✓ QR code displayed for Order ID: QRIS-1234567890
✅ Loading indicator hidden, QR code displayed
```

### Timeout Scenario:
```
🚀 Navigating to payment: Quantity=2, FinalPrice=70000
=== PaymentView Constructor ===
=== Page_Loaded Started ===
--- GenerateAndDisplayQris ---
🔗 Request URL: http://localhost:5000/api/payment/qris?quantity=2
⏳ Sending request to backend...
⏱️ Request timeout: The operation has timed out
❌ Error in Page_Loaded: Request timed out. The backend server may be slow or not responding...
```

## Backend Server Checklist

If freezing still occurs, check:

1. **Is backend running?**
   ```
   Check if http://localhost:5000 is accessible
   ```

2. **Check backend logs**
   - Is `/api/payment/qris` endpoint responding?
   - Are there any errors in backend console?

3. **Test backend directly**
   ```bash
   curl -X POST "http://localhost:5000/api/payment/qris?quantity=1"
   ```

4. **Check firewall/antivirus**
   - May be blocking local HTTP requests

5. **Port already in use?**
   - Another process may be using port 5000

## Quick Fixes if Still Freezing

### Fix 1: Increase Timeout
```csharp
private static readonly HttpClient client = new HttpClient 
{ 
  Timeout = TimeSpan.FromSeconds(30) // Increase to 30 seconds
};
```

### Fix 2: Test Without Backend
Temporarily skip QR generation:
```csharp
private async void Page_Loaded(object sender, RoutedEventArgs e)
{
    // TEMPORARY TEST: Skip API call
    QrLoadingIndicator.Visibility = Visibility.Collapsed;
    PriceText.Text = "TEST MODE - No Backend";
    PriceText.Visibility = Visibility.Visible;
    return;
    
    // ... rest of code
}
```

### Fix 3: Check for Deadlocks
Ensure no `.Result` or `.Wait()` calls on async methods anywhere in the code.

## Prevention Best Practices

1. ✅ Always set timeout on HttpClient
2. ✅ Use async/await properly (never block with .Result or .Wait())
3. ✅ Show loading indicators immediately
4. ✅ Catch and handle all exception types
5. ✅ Provide helpful error messages
6. ✅ Allow users to go back on errors
7. ✅ Add console logging for debugging
8. ✅ Disable buttons during async operations

## Related Files Modified

- `Views\Payment\PaymentView.xaml.cs`
  - Added 15-second HTTP timeout
  - Improved Page_Loaded error handling
  - Added specific exception handling
  - Better console logging

- `Views\PrintingAmount\PrintingAmount.xaml.cs`
  - Added button disable during navigation
  - Error handling in NextButton_Click
  - Prevent double-clicks
