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

            // ✅ Enable kiosk mode protections early
            Console.WriteLine("🔒 Enabling kiosk mode protections...");
            KioskModeService.Instance.DisableEdgeGestures();
            KioskModeService.Instance.DisableTabletModeGestures();

            // Set shutdown mode
            Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // Create MainWindow but don't show yet
            MainWindow mainWindow = new MainWindow();
            Application.Current.MainWindow = mainWindow;

            // ✅ START camera initialization IN PARALLEL (don't wait)
            Console.WriteLine("🎥 Starting camera initialization in background...");
            _cameraInitTask = Task.Run(async () =>
            {
                try
                {
                    await CameraService.Instance.InitializeAsync(0);
                    Console.WriteLine("✅ Camera initialized successfully in background");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Camera initialization failed: {ex.Message}");
                }
            });

            // Show download window - camera is initializing in background
            var downloadWindow = new DownloadFramesWindow();
            downloadWindow.ShowDialog();

            // Check camera status - it might already be ready!
            if (_cameraInitTask.IsCompleted)
            {
                Console.WriteLine("✅ Camera already ready (initialized during download)");
                await _cameraInitTask; // Get any exceptions
            }
            else
            {
                Console.WriteLine($"⏳ Camera still initializing... waiting (typically <2 seconds remaining)");

                // Wait for camera but with timeout
                var completedTask = await Task.WhenAny(_cameraInitTask, Task.Delay(5000));

                if (completedTask == _cameraInitTask)
                {
                    await _cameraInitTask; // Propagate exceptions
                    Console.WriteLine("✅ Camera initialization completed");
                }
                else
                {
                    Console.WriteLine("⚠️ Camera initialization taking longer than expected, continuing anyway...");
                    // Don't block - let it finish in background
                }
            }

            // Show main window
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // ✅ Restore system settings before exit
            Console.WriteLine("🔓 Restoring system settings...");
            KioskModeService.Instance.EnableEdgeGestures();
            KioskModeService.Instance.EnableTabletModeGestures();

            CameraService.Instance.Stop();
            base.OnExit(e);
        }
    }
}
