# Timer Expiration Implementation

## Overview
Implemented automatic handling of 5-minute session timer expiration to ensure users are automatically redirected to the printing page when time runs out, even if they're still taking photos.

## Changes Made

### 1. SessionManager.cs
**Added timer expiration tracking:**
- `IsTimerExpired` property: Boolean flag to track if the timer has expired
- Reset `_isTimerExpired` to `false` when timer starts or resets
- Set `_isTimerExpired` to `true` when timer reaches 00:00

**Purpose:** Provides a global way for views to check if the session expired

### 2. PhotoSession.xaml.cs
**Added timer expiration handler:**
- Subscribed to `SessionManager.TimerExpired` event in `Page_Loaded`
- Unsubscribed in `Page_Unloaded` to prevent memory leaks
- Implemented `OnSessionTimerExpired()` method that:
  - Stops any ongoing countdown or preview timers
  - Checks if at least one photo was taken
  - If no photos: Returns to Idle view
  - If photos exist: Creates final image and navigates to SendAndPrintView
  - Shows appropriate messages to user

**Purpose:** Automatically handle timer expiration during photo session

### 3. SendAndPrintView.xaml.cs
**Added timer expiration detection:**
- Added `_isTimerExpired` field to track timer status
- Reads `SessionManager.IsTimerExpired` in constructor
- Hides BackButton in `Page_Loaded` if timer expired
- Blocks back navigation in `BackButton_Click` with informative message

**Purpose:** Prevent users from going back to edit/retake photos after timer expires

## Behavior Flow

### Normal Flow (Timer Active)
1. User takes photos in PhotoSessionView
2. User can retake photos
3. User clicks Next → EditView → SendAndPrintView
4. User can click Back button to return to editing

### Timer Expired Flow
1. Timer reaches 00:00 during PhotoSessionView
2. `OnSessionTimerExpired()` automatically triggers
3. If no photos taken:
   - Show "Session expired" message
   - Navigate to IdleView after 2 seconds
4. If photos were taken:
   - Show "Time's up! Processing your photos..." message
   - Create final image with available photos (even if incomplete)
   - Navigate directly to SendAndPrintView
   - BackButton is hidden (no way to go back)
   - User must either print or session ends

### Safety Features
1. **No data loss:** If timer expires mid-session, any photos already taken are preserved
2. **Clear messaging:** User sees appropriate messages at each step
3. **No escape:** Once timer expires, user cannot go back to retake/edit
4. **Graceful degradation:** System handles edge cases (no photos, partial photos, etc.)

## Testing Scenarios

### Test 1: Timer expires during countdown
- Expected: Countdown stops, photos processed, navigate to print page

### Test 2: Timer expires while selecting photo to retake
- Expected: Current photos processed, navigate to print page immediately

### Test 3: Timer expires with no photos taken
- Expected: Show expiration message, return to Idle after 2 seconds

### Test 4: Timer expires on print page
- Expected: Back button hidden, user cannot return to editing

### Test 5: User clicks Back button after timer expires
- Expected: Message box appears: "Session time has expired. Please complete the printing process."

## Configuration
- Session duration: 5 minutes (configured in `SessionManager.StartSessionTimer()`)
- To change duration: Modify `TimeSpan.FromMinutes(5)` in SessionManager.cs line 47

## Console Logging
All timer expiration events are logged to console for debugging:
- "⏰ SESSION TIMER EXPIRED IN PHOTO SESSION"
- "⏰ Timer expired: true/false"
- "⏰ Timer expired - Back button hidden"
- "⏰ Back navigation blocked - timer expired"

## Notes
- Timer stops automatically when user clicks Print button (implemented previously)
- Timer resets when returning to Idle view
- Timer expiration is a one-way gate - no going back once expired
- System prioritizes getting user to print page to complete transaction
