using PhotoboothApp.Services;
using System;

namespace PhotoboothApp.Extensions
{
    /// <summary>
    /// Extension methods for easy logging throughout the application
    /// </summary>
    public static class LoggingExtensions
    {
        private static LoggingService Logger => LoggingService.Instance;

        /// <summary>
        /// Log info message with automatic source tracking
        /// </summary>
        public static void LogInfo(this object source, string message)
        {
          Logger.Info($"[{source.GetType().Name}] {message}");
 }

        /// <summary>
        /// Log warning message with automatic source tracking
        /// </summary>
        public static void LogWarning(this object source, string message)
        {
   Logger.Warning($"[{source.GetType().Name}] {message}");
        }

     /// <summary>
        /// Log error message with automatic source tracking
        /// </summary>
        public static void LogError(this object source, string message, Exception? exception = null)
        {
        Logger.Error($"[{source.GetType().Name}] {message}", exception);
        }

/// <summary>
   /// Log debug message with automatic source tracking
        /// </summary>
        public static void LogDebug(this object source, string message)
        {
            Logger.Debug($"[{source.GetType().Name}] {message}");
    }

        /// <summary>
        /// Log session event with automatic source tracking
        /// </summary>
        public static void LogSessionEvent(this object source, string eventName, string details = "")
        {
     Logger.LogSession($"[{source.GetType().Name}] {eventName}", details);
    }

        /// <summary>
        /// Log user action with automatic source tracking
  /// </summary>
        public static void LogUserAction(this object source, string action, string details = "")
        {
            Logger.LogUserAction($"[{source.GetType().Name}] {action}", details);
        }
    }
}
