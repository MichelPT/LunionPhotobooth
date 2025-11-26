# Logging Quick Reference Guide

## Quick Start

### 1. Add using statement
```csharp
using PhotoboothApp.Extensions;
```

### 2. Use logging in any class
```csharp
this.LogInfo("Message");
this.LogWarning("Warning message");
this.LogError("Error message", exception);
```

## Common Patterns

### Basic Logging
```csharp
// Replace Console.WriteLine with:
this.LogInfo("✅ Operation completed");

// Log errors:
catch (Exception ex)
{
    this.LogError("Failed to process", ex);
}
```

### Page/View Loaded
```csharp
private void Page_Loaded(object sender, RoutedEventArgs e)
{
    this.LogInfo("📸 PhotoSessionView loading...");
    
    try
    {
        Initialize();
        this.LogInfo("✅ Initialization complete");
    }
    catch (Exception ex)
    {
        this.LogError("Initialization failed", ex);
    }
}
```

### Button Clicks
```csharp
private void StartButton_Click(object sender, RoutedEventArgs e)
{
    this.LogUserAction("ButtonClicked", "StartButton");
    
    // ... button logic ...
}
```

### Session Events
```csharp
// Log important milestones
this.LogSessionEvent("PhotosTaken", $"{count} photos captured");
this.LogSessionEvent("PaymentCompleted", $"Amount: {amount}");
```

### Method Entry/Exit
```csharp
private async Task ProcessPhotos()
{
 this.LogInfo("Processing photos started");
    
    try
    {
   // ... processing ...
      this.LogInfo("✅ Processing complete");
    }
    catch (Exception ex)
    {
        this.LogError("Processing failed", ex);
        throw;
    }
}
```

## Log Levels

| Level | Method | When to Use |
|-------|--------|-------------|
| **INFO** | `LogInfo()` | Normal flow, important events |
| **WARN** | `LogWarning()` | Potential issues, degraded state |
| **ERROR** | `LogError()` | Failures, exceptions |
| **DEBUG** | `LogDebug()` | Development only (not in release) |
| **SESSION** | `LogSessionEvent()` | Session lifecycle events |
| **USER** | `LogUserAction()` | User interactions |

## Log File Location

```
C:\Projects\lunionphotobooth-app\Logs\photobooth_YYYYMMDD_HHMMSS.log
```

## Viewing Logs

1. **During runtime**: Watch console output
2. **After runtime**: Open log file in `Logs/` directory
3. **Find errors**: Search for `[ERROR]` in log file
4. **Find sessions**: Search for `[SESSION]` in log file

## Tips

✅ **DO:**
- Log entry/exit of important methods
- Log all user actions
- Log all exceptions with context
- Use descriptive messages

❌ **DON'T:**
- Log sensitive data (passwords, tokens)
- Log in tight loops
- Use generic messages ("Error", "Done")
- Ignore exceptions silently

## Example: Full View with Logging

```csharp
using PhotoboothApp.Extensions;
using System;
using System.Windows;
using System.Windows.Controls;

namespace PhotoboothApp.Views.Example
{
    public partial class ExampleView : Page
    {
        public ExampleView()
        {
 InitializeComponent();
        this.LogInfo("ExampleView created");
 }

 private void Page_Loaded(object sender, RoutedEventArgs e)
  {
        this.LogInfo("ExampleView loading...");
   this.LogSessionEvent("PageLoaded", "ExampleView");
            
  try
  {
    Initialize();
       this.LogInfo("✅ ExampleView initialized successfully");
     }
     catch (Exception ex)
            {
 this.LogError("Failed to initialize ExampleView", ex);
   MessageBox.Show($"Error: {ex.Message}");
    }
      }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "ExampleButton");
         
       try
            {
                ProcessAction();
                this.LogInfo("✅ Action processed successfully");
  }
     catch (Exception ex)
   {
      this.LogError("Action processing failed", ex);
     MessageBox.Show($"Error: {ex.Message}");
            }
        }

        private void ProcessAction()
   {
            this.LogInfo("Processing action...");
       
            // ... action logic ...
    
            this.LogInfo("Action processing complete");
     }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
   this.LogInfo("ExampleView unloading...");
  this.LogSessionEvent("PageUnloaded", "ExampleView");
     
     try
   {
          Cleanup();
       this.LogInfo("✅ Cleanup complete");
          }
 catch (Exception ex)
  {
     this.LogError("Cleanup failed", ex);
 }
        }
    }
}
```

## Global Exception Handling

Already configured in `App.xaml.cs` - **all unhandled exceptions** are automatically logged!

```
[2024-01-16 10:15:23.456] [ERROR] [T01] ═══════════════════════════════════════
[2024-01-16 10:15:23.456] [ERROR] [T01] UNHANDLED DISPATCHER EXCEPTION
[2024-01-16 10:15:23.456] [ERROR] [T01]    Exception: NullReferenceException
[2024-01-16 10:15:23.456] [ERROR] [T01]    Stack Trace: at MyMethod()...
[2024-01-16 10:15:23.456] [ERROR] [T01] ═══════════════════════════════════════
```

## Questions?

- See `COMPREHENSIVE_LOGGING_SYSTEM.md` for full documentation
- Check `Services\LoggingService.cs` for implementation
- Review `Extensions\LoggingExtensions.cs` for extension methods
