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
      Console.WriteLine($"📄 Print quantity set to: {_printQuantity}");
            }
    }
     
        // Payment information
        public static string? OrderId
        {
            get => _orderId;
            set
    {
                _orderId = value;
                Console.WriteLine($"🧾 Order ID set to: {_orderId}");
   }
        }
    
        public static string? VoucherCode
      {
            get => _voucherCode;
          set
     {
             _voucherCode = value;
          Console.WriteLine($"🎟️ Voucher code set to: {_voucherCode ?? "None"}");
        }
        }
     
        public static decimal OriginalPrice
        {
            get => _originalPrice;
  set
{
   _originalPrice = value;
    Console.WriteLine($"💰 Original price set to: Rp {_originalPrice:N0}");
    }
        }
        
     public static decimal DiscountAmount
        {
         get => _discountAmount;
  set
            {
        _discountAmount = value;
   Console.WriteLine($"🎁 Discount amount set to: Rp {_discountAmount:N0}");
     }
        }
        
        public static decimal FinalPrice
        {
          get => _finalPrice;
       set
            {
  _finalPrice = value;
 Console.WriteLine($"💵 Final price set to: Rp {_finalPrice:N0}");
   }
        }
        
        // Frame selection
    public static string? SelectedFrameName
        {
          get => _selectedFrameName;
            set
            {
   _selectedFrameName = value;
             Console.WriteLine($"🖼️ Selected frame name: {_selectedFrameName ?? "None"}");
  }
        }
        
        public static string? SelectedFrameCategory
        {
            get => _selectedFrameCategory;
set
      {
        _selectedFrameCategory = value;
     Console.WriteLine($"📁 Selected frame category: {_selectedFrameCategory ?? "None"}");
        }
        }
        
     public static string? SelectedFramePath
        {
            get => _selectedFramePath;
            set
            {
          _selectedFramePath = value;
  Console.WriteLine($"📂 Selected frame path: {_selectedFramePath ?? "None"}");
            }
        }
        
        // Photo session data
        public static string? SessionFolderPath
        {
   get => _sessionFolderPath;
       set
            {
  _sessionFolderPath = value;
       Console.WriteLine($"📁 Session folder path: {_sessionFolderPath ?? "None"}");
            }
        }
    
        public static string? FinalImagePath
     {
   get => _finalImagePath;
      set
       {
        _finalImagePath = value;
      Console.WriteLine($"🖼️ Final image path: {_finalImagePath ?? "None"}");
      }
   }
        
        public static DateTime SessionStartTime
   {
            get => _sessionStartTime;
   set
{
              _sessionStartTime = value;
                Console.WriteLine($"⏰ Session start time: {_sessionStartTime}");
            }
        }
        
        public static List<string> FramesUsed
        {
       get => _framesUsed;
  set
    {
   _framesUsed = value ?? new List<string>();
        Console.WriteLine($"🖼️ Frames used: {string.Join(", ", _framesUsed)}");
            }
}
        
      // Upload and sharing
        public static string? GoogleDriveUrl
        {
      get => _googleDriveUrl;
         set
    {
    _googleDriveUrl = value;
            Console.WriteLine($"☁️ Google Drive URL: {(_googleDriveUrl != null ? "Set" : "None")}");
          }
        }
     
        public static string? RecipientEmail
        {
            get => _recipientEmail;
            set
 {
      _recipientEmail = value;
  Console.WriteLine($"📧 Recipient email: {_recipientEmail ?? "None"}");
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
        Console.WriteLine("⏱️ Timer already running");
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
    Console.WriteLine("⏱️ Session timer started (5:00)");
        }

        /// <summary>
      /// Stop the session timer
        /// </summary>
        public static void StopSessionTimer()
    {
        _sessionTimer?.Stop();
 _sessionTimer = null;
            Console.WriteLine("⏹️ Session timer stopped");
    }

        /// <summary>
        /// Reset session timer and clear all session data
        /// </summary>
        public static void ResetSessionTimer()
        {
StopSessionTimer();
      _remainingTime = TimeSpan.Zero;
      _isTimerExpired = false;
  Console.WriteLine("🔄 Session timer reset");
        }
        
        /// <summary>
        /// Reset all session data (called when returning to idle)
        /// </summary>
      public static void ResetSessionData()
        {
        Console.WriteLine("\n═══════════════════════════════════════");
        Console.WriteLine("🔄 RESETTING ALL SESSION DATA");
        Console.WriteLine("═══════════════════════════════════════");
       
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
            
   Console.WriteLine("✅ All session data cleared");
       Console.WriteLine("═══════════════════════════════════════\n");
        }
        
        /// <summary>
        /// Print current session state for debugging
        /// </summary>
   public static void PrintSessionState()
        {
            Console.WriteLine("\n═══════════════════════════════════════");
    Console.WriteLine("📊 CURRENT SESSION STATE");
       Console.WriteLine("═══════════════════════════════════════");
            Console.WriteLine($"⏱️  Timer: {_remainingTime:mm\\:ss} (Expired: {_isTimerExpired})");
            Console.WriteLine($"📄 Print Quantity: {_printQuantity}");
       Console.WriteLine($"🧾 Order ID: {_orderId ?? "None"}");
            Console.WriteLine($"🎟️  Voucher: {_voucherCode ?? "None"}");
            Console.WriteLine($"💰 Original Price: Rp {_originalPrice:N0}");
  Console.WriteLine($"🎁 Discount: Rp {_discountAmount:N0}");
            Console.WriteLine($"💵 Final Price: Rp {_finalPrice:N0}");
            Console.WriteLine($"🖼️  Frame: {_selectedFrameName ?? "None"}");
            Console.WriteLine($"📁 Category: {_selectedFrameCategory ?? "None"}");
            Console.WriteLine($"📂 Frame Path: {_selectedFramePath ?? "None"}");
            Console.WriteLine($"📁 Session Folder: {_sessionFolderPath ?? "None"}");
            Console.WriteLine($"🖼️  Final Image: {_finalImagePath ?? "None"}");
   Console.WriteLine($"⏰ Start Time: {_sessionStartTime}");
            Console.WriteLine($"🖼️  Frames Used: {(_framesUsed.Count > 0 ? string.Join(", ", _framesUsed) : "None")}");
     Console.WriteLine($"☁️  Google Drive: {(_googleDriveUrl != null ? "Uploaded" : "Not uploaded")}");
   Console.WriteLine($"📧 Email: {_recipientEmail ?? "None"}");
  Console.WriteLine("═══════════════════════════════════════\n");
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
     Console.WriteLine("⏰ Session timer expired - triggering expiration event");
                TimerExpired?.Invoke();
            }
        }
    }
}
