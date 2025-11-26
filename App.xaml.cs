using PhotoboothApp.Services;
using PhotoboothApp.Windows;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace PhotoboothApp
{
    public partial class App : Application
    {
        private Task? _cameraInitTask;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

          // ✅ FIRST: Initialize logging service
     var logger = LoggingService.Instance;
            logger.Info("═══════════════════════════════════════════════════════════════");
          logger.Info("APPLICATION STARTING");
     logger.Info("═══════════════════════════════════════════════════════════════");
            logger.LogSession("ApplicationStartup", "Photobooth application starting");

            // ✅ Setup global exception handlers
            SetupExceptionHandlers();

         // ✅ Enable kiosk mode protections early
         logger.Info("🔒 Enabling kiosk mode protections...");
      Console.WriteLine("🔒 Enabling kiosk mode protections...");
            try
            {
 KioskModeService.Instance.DisableEdgeGestures();
  KioskModeService.Instance.DisableTabletModeGestures();
      logger.Info("✅ Kiosk mode protections enabled");
            }
            catch (Exception ex)
            {
         logger.Error("Failed to enable kiosk mode", ex);
   }

    // Set shutdown mode
    Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
            logger.Info("Shutdown mode set to OnMainWindowClose");

    // Create MainWindow but don't show yet
            logger.Info("Creating MainWindow...");
      MainWindow mainWindow = new MainWindow();
            Application.Current.MainWindow = mainWindow;

     // ✅ START camera initialization IN PARALLEL (don't wait)
  logger.Info("🎥 Starting camera initialization in background...");
      Console.WriteLine("🎥 Starting camera initialization in background...");
          _cameraInitTask = Task.Run(async () =>
            {
        try
      {
       logger.Info("Camera initialization task started");
      await CameraService.Instance.InitializeAsync(0);
       logger.Info("✅ Camera initialized successfully in background");
    Console.WriteLine("✅ Camera initialized successfully in background");
                }
    catch (Exception ex)
     {
        logger.Error($"⚠️ Camera initialization failed", ex);
      Console.WriteLine($"⚠️ Camera initialization failed: {ex.Message}");
             }
   });

            // Show download window - camera is initializing in background
            logger.Info("Showing download frames window...");
            var downloadWindow = new DownloadFramesWindow();
            downloadWindow.ShowDialog();
     logger.Info("Download frames window closed");

            // Check camera status - it might already be ready!
            if (_cameraInitTask.IsCompleted)
            {
     logger.Info("✅ Camera already ready (initialized during download)");
      Console.WriteLine("✅ Camera already ready (initialized during download)");
      try
                {
   await _cameraInitTask; // Get any exceptions
          }
        catch (Exception ex)
          {
       logger.Error("Camera initialization completed with error", ex);
    }
         }
        else
   {
 logger.Info($"⏳ Camera still initializing... waiting (typically <2 seconds remaining)");
      Console.WriteLine($"⏳ Camera still initializing... waiting (typically <2 seconds remaining)");

                // Wait for camera but with timeout
        var completedTask = await Task.WhenAny(_cameraInitTask, Task.Delay(5000));

            if (completedTask == _cameraInitTask)
                {
         try
         {
        await _cameraInitTask; // Propagate exceptions
  logger.Info("✅ Camera initialization completed");
          Console.WriteLine("✅ Camera initialization completed");
  }
     catch (Exception ex)
          {
      logger.Error("Camera initialization failed", ex);
            }
           }
 else
     {
    logger.Warning("⚠️ Camera initialization taking longer than expected, continuing anyway...");
         Console.WriteLine("⚠️ Camera initialization taking longer than expected, continuing anyway...");
           // Don't block - let it finish in background
                }
}

          // Cleanup old logs (keep last 30 days)
            try
      {
        logger.CleanupOldLogs(30);
   }
     catch (Exception ex)
     {
     logger.Warning($"Failed to cleanup old logs: {ex.Message}");
     }

            // Show main window
            logger.Info("Showing main window...");
  logger.LogSession("ApplicationReady", "Application fully initialized and ready");
    mainWindow.Show();
        }

        /// <summary>
        /// Setup global exception handlers to catch unhandled exceptions
        /// </summary>
        private void SetupExceptionHandlers()
        {
     var logger = LoggingService.Instance;

            // ✅ Handle UI thread exceptions
  Application.Current.DispatcherUnhandledException += (sender, e) =>
       {
                logger.Error("═══════════════════════════════════════════════════════════════");
  logger.Error("UNHANDLED DISPATCHER EXCEPTION", e.Exception);
logger.Error("═══════════════════════════════════════════════════════════════");

  // Show error to user
             MessageBox.Show(
       $"An unexpected error occurred:\n\n{e.Exception.Message}\n\nThe application will attempt to continue.\n\nPlease check the log file for details.",
             "Application Error",
         MessageBoxButton.OK,
            MessageBoxImage.Error);

       // Mark as handled to prevent crash
         e.Handled = true;

                logger.Info("Exception marked as handled, application continuing");
            };

  // ✅ Handle non-UI thread exceptions
     AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
  var exception = e.ExceptionObject as Exception;
           logger.Error("═══════════════════════════════════════════════════════════════");
    logger.Error("UNHANDLED APPDOMAIN EXCEPTION", exception);
       logger.Error($"IsTerminating: {e.IsTerminating}");
     logger.Error("═══════════════════════════════════════════════════════════════");

         if (e.IsTerminating)
          {
 logger.Error("Application is terminating due to unhandled exception");
           // Force flush logs before termination
  LoggingService.Instance.Close();
          }
      };

            // ✅ Handle task exceptions
  TaskScheduler.UnobservedTaskException += (sender, e) =>
      {
       logger.Error("═══════════════════════════════════════════════════════════════");
          logger.Error("UNOBSERVED TASK EXCEPTION", e.Exception);
           logger.Error("═══════════════════════════════════════════════════════════════");

     // Mark as observed to prevent crash
         e.SetObserved();

     logger.Info("Task exception marked as observed");
            };

            logger.Info("✅ Global exception handlers configured");
        }

    protected override void OnExit(ExitEventArgs e)
        {
            var logger = LoggingService.Instance;

         logger.Info("═══════════════════════════════════════════════════════════════");
   logger.Info("APPLICATION SHUTTING DOWN");
   logger.Info("═══════════════════════════════════════════════════════════════");
          logger.LogSession("ApplicationShutdown", $"Exit code: {e.ApplicationExitCode}");

    // ✅ Restore system settings before exit
            logger.Info("🔓 Restoring system settings...");
Console.WriteLine("🔓 Restoring system settings...");
          try
            {
          KioskModeService.Instance.EnableEdgeGestures();
        KioskModeService.Instance.EnableTabletModeGestures();
     logger.Info("✅ System settings restored");
      }
        catch (Exception ex)
            {
         logger.Error("Failed to restore system settings", ex);
     }

            // Stop camera service
     try
            {
     logger.Info("Stopping camera service...");
       CameraService.Instance.Stop();
   logger.Info("✅ Camera service stopped");
        }
            catch (Exception ex)
            {
      logger.Error("Failed to stop camera service", ex);
            }

     // Close logging service
logger.LogSession("ApplicationExit", "Application exiting normally");
   logger.Info("═══════════════════════════════════════════════════════════════");
            logger.Close();

          base.OnExit(e);
        }
    }
}
