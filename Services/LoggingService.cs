using System;
using System.IO;
using System.Text;
using System.Threading;

namespace PhotoboothApp.Services
{
    /// <summary>
    /// Comprehensive logging service that writes to both console and file.
    /// Logs persist after application closes for debugging and audit purposes.
    /// </summary>
    public sealed class LoggingService
    {
        private static readonly Lazy<LoggingService> _instance = new Lazy<LoggingService>(() => new LoggingService());
        public static LoggingService Instance => _instance.Value;

        private readonly string _logDirectory;
     private readonly string _currentLogFile;
        private readonly object _logLock = new object();
        private StreamWriter? _logWriter;
        private bool _isInitialized = false;

        private LoggingService()
        {
         // Create logs directory in application folder
         _logDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
         Directory.CreateDirectory(_logDirectory);

    // Create log file with timestamp
    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
    _currentLogFile = Path.Combine(_logDirectory, $"photobooth_{timestamp}.log");

     Initialize();
        }

        private void Initialize()
      {
   try
       {
    // Open log file for writing (append mode)
           _logWriter = new StreamWriter(_currentLogFile, append: true, encoding: Encoding.UTF8)
    {
    AutoFlush = true // Ensure logs are written immediately
          };

       _isInitialized = true;

      // Write header
      WriteLogHeader();

 Console.WriteLine($"📝 Logging initialized: {_currentLogFile}");
         }
            catch (Exception ex)
    {
    Console.WriteLine($"⚠️ Failed to initialize logging: {ex.Message}");
           _isInitialized = false;
            }
        }

        private void WriteLogHeader()
        {
      if (_logWriter == null) return;

     _logWriter.WriteLine("═══════════════════════════════════════════════════════════════");
    _logWriter.WriteLine($"  Lunion Photobooth Application Log");
            _logWriter.WriteLine($"  Session Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    _logWriter.WriteLine($"  Application Version: {GetApplicationVersion()}");
    _logWriter.WriteLine($"  OS: {Environment.OSVersion}");
       _logWriter.WriteLine($"  .NET Version: {Environment.Version}");
    _logWriter.WriteLine($"  Machine: {Environment.MachineName}");
            _logWriter.WriteLine($"  User: {Environment.UserName}");
   _logWriter.WriteLine("═══════════════════════════════════════════════════════════════");
       _logWriter.WriteLine();
     }

        private string GetApplicationVersion()
        {
     try
      {
       var assembly = System.Reflection.Assembly.GetExecutingAssembly();
  var version = assembly.GetName().Version;
    return version?.ToString() ?? "Unknown";
    }
 catch
     {
                return "Unknown";
            }
    }

        /// <summary>
        /// Log informational message
        /// </summary>
        public void Info(string message)
    {
            Log("INFO", message);
        }

        /// <summary>
        /// Log warning message
        /// </summary>
      public void Warning(string message)
        {
   Log("WARN", message);
   }

        /// <summary>
        /// Log error message
   /// </summary>
        public void Error(string message, Exception? exception = null)
     {
      if (exception != null)
    {
      Log("ERROR", $"{message}\n   Exception: {exception.Message}\n   Stack Trace: {exception.StackTrace}");
 }
     else
     {
    Log("ERROR", message);
       }
        }

        /// <summary>
        /// Log debug message (only in debug builds)
        /// </summary>
     public void Debug(string message)
        {
#if DEBUG
   Log("DEBUG", message);
#endif
     }

        /// <summary>
      /// Log with custom level
        /// </summary>
        private void Log(string level, string message)
 {
      if (!_isInitialized) return;

       string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
 string threadId = Thread.CurrentThread.ManagedThreadId.ToString().PadLeft(3);
            string formattedMessage = $"[{timestamp}] [{level.PadRight(5)}] [T{threadId}] {message}";

            lock (_logLock)
            {
    try
                {
   // Write to console (existing behavior)
   Console.WriteLine(formattedMessage);

 // Write to log file
    _logWriter?.WriteLine(formattedMessage);
       }
             catch (Exception ex)
       {
           // Fallback to console only if file writing fails
        Console.WriteLine($"⚠️ Logging error: {ex.Message}");
     }
      }
        }

        /// <summary>
        /// Log session event (for audit trail)
        /// </summary>
        public void LogSession(string eventName, string details = "")
        {
            string message = string.IsNullOrEmpty(details) 
     ? $"SESSION: {eventName}" 
           : $"SESSION: {eventName} - {details}";
     Log("SESSION", message);
        }

        /// <summary>
      /// Log user action (for analytics)
        /// </summary>
        public void LogUserAction(string action, string details = "")
        {
   string message = string.IsNullOrEmpty(details)
  ? $"USER: {action}"
            : $"USER: {action} - {details}";
  Log("USER", message);
        }

      /// <summary>
        /// Clean up old log files (keep last 30 days)
        /// </summary>
     public void CleanupOldLogs(int daysToKeep = 30)
        {
     try
        {
              var cutoffDate = DateTime.Now.AddDays(-daysToKeep);
        var logFiles = Directory.GetFiles(_logDirectory, "photobooth_*.log");

    int deletedCount = 0;
        foreach (var logFile in logFiles)
         {
        var fileInfo = new FileInfo(logFile);
               if (fileInfo.CreationTime < cutoffDate)
 {
   File.Delete(logFile);
             deletedCount++;
       }
   }

if (deletedCount > 0)
           {
    Info($"Cleaned up {deletedCount} old log files (older than {daysToKeep} days)");
       }
        }
    catch (Exception ex)
            {
     Warning($"Failed to cleanup old logs: {ex.Message}");
  }
        }

     /// <summary>
      /// Get current log file path
        /// </summary>
    public string GetCurrentLogFile() => _currentLogFile;

        /// <summary>
        /// Get log directory path
     /// </summary>
        public string GetLogDirectory() => _logDirectory;

        /// <summary>
        /// Flush and close log file
        /// </summary>
public void Close()
        {
    lock (_logLock)
            {
                try
                {
   if (_logWriter != null)
          {
                _logWriter.WriteLine();
       _logWriter.WriteLine("═══════════════════════════════════════════════════════════════");
    _logWriter.WriteLine($"  Session Ended: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
          _logWriter.WriteLine("═══════════════════════════════════════════════════════════════");
      _logWriter.Flush();
           _logWriter.Close();
                  _logWriter.Dispose();
              _logWriter = null;
 }

  Console.WriteLine($"📝 Log file closed: {_currentLogFile}");
 }
    catch (Exception ex)
      {
          Console.WriteLine($"⚠️ Error closing log file: {ex.Message}");
  }
   }
   }
    }
}
