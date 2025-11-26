using PhotoboothApp.Extensions;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;

namespace PhotoboothApp
{
    /// <summary>
    /// Manages session state and data across the entire photobooth workflow
    /// </summary>
    public static class SessionManager
    {
     private static DispatcherTimer? _sessionTimer;
        private static TimeSpan _remainingTime;
        
        // ===== Session Data Properties =====
      
        // Timer and expiration tracking
 private static bool _isTimerExpired = false;
        
        // Print settings
        private static int _printQuantity = 1;
        
     // Payment information
        private static string? _orderId = null;
        private static string? _voucherCode = null;
        private static decimal _originalPrice = 0m;
     private static decimal _discountAmount = 0m;
        private static decimal _finalPrice = 0m;
        
     // Frame selection
  private static string? _selectedFrameName = null;
        private static string? _selectedFrameCategory = null;
        private static string? _selectedFramePath = null;
  
    // Photo session data
      private static string? _sessionFolderPath = null;
        private static string? _finalImagePath = null;
        private static DateTime _sessionStartTime = DateTime.Now;
private static List<string> _framesUsed = new List<string>();
   
        // Upload and sharing
        private static string? _googleDriveUrl = null;
        private static string? _recipientEmail = null;

        // Logger instance for static class
        private static readonly object _loggerContext = new object();

   // ===== Events =====
      
        public static event Action<TimeSpan>? TimerTick;
        public static event Action? TimerExpired;

        // ===== Public Properties =====
        
        // Timer properties
        public static TimeSpan RemainingTime => _remainingTime;
        public static bool IsTimerExpired => _isTimerExpired;
     
    // Print settings
        public static int PrintQuantity
        {
   get => _printQuantity;
   set
    {
     _printQuantity = value;
        _loggerContext.LogInfo($"📄 Print quantity set to: {_printQuantity}");
         }
        }
     
        // Payment information
        public static string? OrderId
        {
            get => _orderId;
 set
 {
            _orderId = value;
       _loggerContext.LogInfo($"🧾 Order ID set to: {_orderId}");
            }
  }
    
        public static string? VoucherCode
        {
            get => _voucherCode;
    set
     {
     _voucherCode = value;
     _loggerContext.LogInfo($"🎟️ Voucher code set to: {_voucherCode ?? "None"}");
    }
  }
     
        public static decimal OriginalPrice
        {
            get => _originalPrice;
set
 {
          _originalPrice = value;
  _loggerContext.LogInfo($"💰 Original price set to: Rp {_originalPrice:N0}");
            }
        }
        
        public static decimal DiscountAmount
        {
         get => _discountAmount;
            set
      {
    _discountAmount = value;
     _loggerContext.LogInfo($"🎁 Discount amount set to: Rp {_discountAmount:N0}");
            }
        }
     
        public static decimal FinalPrice
        {
  get => _finalPrice;
     set
   {
        _finalPrice = value;
       _loggerContext.LogInfo($"💵 Final price set to: Rp {_finalPrice:N0}");
            }
        }
        
     // Frame selection
        public static string? SelectedFrameName
        {
            get => _selectedFrameName;
          set
            {
          _selectedFrameName = value;
      _loggerContext.LogInfo($"🖼️ Selected frame name: {_selectedFrameName ?? "None"}");
          }
        }
        
        public static string? SelectedFrameCategory
        {
            get => _selectedFrameCategory;
   set
            {
     _selectedFrameCategory = value;
         _loggerContext.LogInfo($"📁 Selected frame category: {_selectedFrameCategory ?? "None"}");
     }
        }
    
        public static string? SelectedFramePath
        {
      get => _selectedFramePath;
set
            {
                _selectedFramePath = value;
     _loggerContext.LogInfo($"📂 Selected frame path: {_selectedFramePath ?? "None"}");
      }
        }
        
// Photo session data
 public static string? SessionFolderPath
        {
          get => _sessionFolderPath;
            set
            {
       _sessionFolderPath = value;
           _loggerContext.LogInfo($"📁 Session folder path: {_sessionFolderPath ?? "None"}");
            }
        }
    
     public static string? FinalImagePath
  {
     get => _finalImagePath;
   set
       {
        _finalImagePath = value;
     _loggerContext.LogInfo($"🖼️ Final image path: {_finalImagePath ?? "None"}");
            }
   }
        
        public static DateTime SessionStartTime
        {
          get => _sessionStartTime;
         set
            {
       _sessionStartTime = value;
        _loggerContext.LogInfo($"⏰ Session start time: {_sessionStartTime}");
          }
   }
        
      public static List<string> FramesUsed
        {
   get => _framesUsed;
     set
            {
         _framesUsed = value ?? new List<string>();
       _loggerContext.LogInfo($"🖼️ Frames used: {string.Join(", ", _framesUsed)}");
   }
}
        
        // Upload and sharing
        public static string? GoogleDriveUrl
      {
        get => _googleDriveUrl;
            set
 {
         _googleDriveUrl = value;
      _loggerContext.LogInfo($"☁️ Google Drive URL: {(_googleDriveUrl != null ? "Set" : "None")}");
     }
     }
     
    public static string? RecipientEmail
  {
            get => _recipientEmail;
       set
   {
             _recipientEmail = value;
_loggerContext.LogInfo($"📧 Recipient email: {_recipientEmail ?? "None"}");
  }
 }

  // ===== Methods =====
  
     /// <summary>
        /// Get remaining time on session timer
        /// </summary>
        public static TimeSpan GetRemainingTime()
        {
            return _remainingTime;
        }

        /// <summary>
        /// Start the 5-minute session timer
     /// </summary>
   public static void StartSessionTimer()
        {
 if (_sessionTimer != null && _sessionTimer.IsEnabled)
       {
           _loggerContext.LogWarning("Timer already running");
     return;
   }

    _remainingTime = TimeSpan.FromMinutes(5);
      _isTimerExpired = false;
            _sessionStartTime = DateTime.Now;

        _sessionTimer = new DispatcherTimer
            {
          Interval = TimeSpan.FromSeconds(1)
    };

_sessionTimer.Tick += OnTimerTick;
        _sessionTimer.Start();

         TimerTick?.Invoke(_remainingTime);
_loggerContext.LogInfo("⏱️ Session timer started (5:00)");
  _loggerContext.LogSessionEvent("TimerStarted", "5:00 session timer");
   }

        /// <summary>
        /// Stop the session timer
/// </summary>
        public static void StopSessionTimer()
        {
            _sessionTimer?.Stop();
         _sessionTimer = null;
            _loggerContext.LogInfo("⏹️ Session timer stopped");
        }

        /// <summary>
        /// Reset session timer and clear all session data
        /// </summary>
public static void ResetSessionTimer()
        {
      StopSessionTimer();
          _remainingTime = TimeSpan.Zero;
       _isTimerExpired = false;
       _loggerContext.LogInfo("🔄 Session timer reset");
        }
        
        /// <summary>
        /// Reset all session data (called when returning to idle)
        /// </summary>
      public static void ResetSessionData()
     {
   _loggerContext.LogInfo("═══════════════════════════════════════");
_loggerContext.LogInfo("🔄 RESETTING ALL SESSION DATA");
      _loggerContext.LogInfo("═══════════════════════════════════════");
       
     // Reset timer
      ResetSessionTimer();

         // Reset all data
       _printQuantity = 1;
 _orderId = null;
  _voucherCode = null;
      _originalPrice = 0m;
            _discountAmount = 0m;
        _finalPrice = 0m;
_selectedFrameName = null;
    _selectedFrameCategory = null;
    _selectedFramePath = null;
            _sessionFolderPath = null;
         _finalImagePath = null;
     _sessionStartTime = DateTime.Now;
            _framesUsed = new List<string>();
    _googleDriveUrl = null;
  _recipientEmail = null;
            
_loggerContext.LogInfo("✅ All session data cleared");
        _loggerContext.LogSessionEvent("SessionReset", "All data cleared");
      _loggerContext.LogInfo("═══════════════════════════════════════");
        }
      
        /// <summary>
        /// Print current session state for debugging
    /// </summary>
    public static void PrintSessionState()
        {
            _loggerContext.LogInfo("═══════════════════════════════════════");
  _loggerContext.LogInfo("📊 CURRENT SESSION STATE");
            _loggerContext.LogInfo("═══════════════════════════════════════");
            _loggerContext.LogInfo($"⏱️  Timer: {_remainingTime:mm\\:ss} (Expired: {_isTimerExpired})");
         _loggerContext.LogInfo($"📄 Print Quantity: {_printQuantity}");
            _loggerContext.LogInfo($"🧾 Order ID: {_orderId ?? "None"}");
     _loggerContext.LogInfo($"🎟️  Voucher: {_voucherCode ?? "None"}");
        _loggerContext.LogInfo($"💰 Original Price: Rp {_originalPrice:N0}");
          _loggerContext.LogInfo($"🎁 Discount: Rp {_discountAmount:N0}");
            _loggerContext.LogInfo($"💵 Final Price: Rp {_finalPrice:N0}");
            _loggerContext.LogInfo($"🖼️  Frame: {_selectedFrameName ?? "None"}");
      _loggerContext.LogInfo($"📁 Category: {_selectedFrameCategory ?? "None"}");
     _loggerContext.LogInfo($"📂 Frame Path: {_selectedFramePath ?? "None"}");
        _loggerContext.LogInfo($"📁 Session Folder: {_sessionFolderPath ?? "None"}");
     _loggerContext.LogInfo($"🖼️  Final Image: {_finalImagePath ?? "None"}");
       _loggerContext.LogInfo($"⏰ Start Time: {_sessionStartTime}");
         _loggerContext.LogInfo($"🖼️  Frames Used: {(_framesUsed.Count > 0 ? string.Join(", ", _framesUsed) : "None")}");
        _loggerContext.LogInfo($"☁️  Google Drive: {(_googleDriveUrl != null ? "Uploaded" : "Not uploaded")}");
    _loggerContext.LogInfo($"📧 Email: {_recipientEmail ?? "None"}");
 _loggerContext.LogInfo("═══════════════════════════════════════");
   }

        private static void OnTimerTick(object? sender, EventArgs e)
        {
   if (_remainingTime > TimeSpan.Zero)
    {
    _remainingTime = _remainingTime.Subtract(TimeSpan.FromSeconds(1));
         TimerTick?.Invoke(_remainingTime);
            }
            else
   {
    _sessionTimer?.Stop();
                _isTimerExpired = true;
      _loggerContext.LogWarning("⏰ Session timer expired - triggering expiration event");
 _loggerContext.LogSessionEvent("TimerExpired", $"Session duration: {DateTime.Now - _sessionStartTime}");
              TimerExpired?.Invoke();
            }
        }
    }
}
