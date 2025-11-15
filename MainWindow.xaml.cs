using PhotoboothApp.Services;
using PhotoboothApp.Views.Idle;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace PhotoboothApp
{
    public partial class MainWindow : Window
    {
        // Windows API for disabling edge gestures
        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(int uiAction, int uiParam, IntPtr pvParam, int fWinIni);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SPI_SETWORKAREA = 0x002F;
        private const int SW_HIDE = 0;
        private const int SW_SHOW = 5;

        private bool _isKioskMode = false;
        private IntPtr _taskbarHandle;

        public MainWindow()
        {
            InitializeComponent();
            this.Loaded += MainWindow_Loaded;
            this.Closed += MainWindow_Closed;

            // Set window properties for kiosk mode
            this.WindowStyle = WindowStyle.None;
            this.WindowState = WindowState.Maximized;
            this.ResizeMode = ResizeMode.NoResize;
            this.Topmost = true;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Enable kiosk mode
            EnableKioskMode();

            // Navigate to IdleView
            MainFrame.Navigate(new IdleView());
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            // Disable kiosk mode when closing
            DisableKioskMode();
        }

        private void EnableKioskMode()
        {
            if (_isKioskMode) return;

            try
            {
                // Get window handle
                var windowInteropHelper = new WindowInteropHelper(this);
                var hwnd = windowInteropHelper.Handle;

                if (hwnd != IntPtr.Zero)
                {
                    // Add hook to disable Windows key and edge gestures
                    HwndSource source = HwndSource.FromHwnd(hwnd);
                    source?.AddHook(WndProc);

                    // Hide taskbar
                    HideTaskbar();

                    // Prevent window from being deactivated
                    this.Deactivated += MainWindow_Deactivated;

                    _isKioskMode = true;
                    Console.WriteLine("✅ Kiosk mode enabled - touch gestures disabled");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Failed to enable kiosk mode: {ex.Message}");
            }
        }

        private void DisableKioskMode()
        {
            if (!_isKioskMode) return;

            try
            {
                // Show taskbar
                ShowTaskbar();

                // Remove deactivation handler
                this.Deactivated -= MainWindow_Deactivated;

                _isKioskMode = false;
                Console.WriteLine("✅ Kiosk mode disabled");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Failed to disable kiosk mode: {ex.Message}");
            }
        }

        private void MainWindow_Deactivated(object? sender, EventArgs e)
        {
            // Immediately reactivate if deactivated (prevents minimizing)
            this.Activate();
            this.Topmost = true;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_SYSCOMMAND = 0x0112;
            const int SC_MINIMIZE = 0xF020;
            const int SC_MAXIMIZE = 0xF030;
            const int SC_CLOSE = 0xF060;
            const int WM_CLOSE = 0x0010;

            // Block minimize via touch gestures or system commands
            if (msg == WM_SYSCOMMAND)
            {
                int command = wParam.ToInt32() & 0xFFF0;

                if (command == SC_MINIMIZE)
                {
                    // Block minimize
                    handled = true;
                    Console.WriteLine("🚫 Minimize blocked (touch gesture detected)");
                    return IntPtr.Zero;
                }
            }

            // Allow Alt+F4 to close (WM_CLOSE)
            if (msg == WM_CLOSE)
            {
                // Check if Alt key is pressed (Alt+F4)
                if (Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt))
                {
                    Console.WriteLine("✅ Alt+F4 detected - allowing close");
                    DisableKioskMode();
                    handled = false; // Allow close
                }
                else
                {
                    // Block other close attempts (touch gestures, etc.)
                    handled = true;
                    Console.WriteLine("🚫 Close blocked (not Alt+F4)");
                    return IntPtr.Zero;
                }
            }

            return IntPtr.Zero;
        }

        private void HideTaskbar()
        {
            try
            {
                _taskbarHandle = FindWindow("Shell_TrayWnd", null);
                if (_taskbarHandle != IntPtr.Zero)
                {
                    ShowWindow(_taskbarHandle, SW_HIDE);
                }

                // Also hide secondary taskbars on multiple monitors
                IntPtr secondaryTaskbar = FindWindow("Shell_SecondaryTrayWnd", null);
                if (secondaryTaskbar != IntPtr.Zero)
                {
                    ShowWindow(secondaryTaskbar, SW_HIDE);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Failed to hide taskbar: {ex.Message}");
            }
        }

        private void ShowTaskbar()
        {
            try
            {
                if (_taskbarHandle != IntPtr.Zero)
                {
                    ShowWindow(_taskbarHandle, SW_SHOW);
                }

                // Show secondary taskbars
                IntPtr secondaryTaskbar = FindWindow("Shell_SecondaryTrayWnd", null);
                if (secondaryTaskbar != IntPtr.Zero)
                {
                    ShowWindow(secondaryTaskbar, SW_SHOW);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Failed to show taskbar: {ex.Message}");
            }
        }

        // Override PreviewKeyDown to allow Alt+F4
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            // Allow Alt+F4 specifically
            if ((e.SystemKey == Key.F4) && (Keyboard.Modifiers == ModifierKeys.Alt))
            {
                Console.WriteLine("✅ Alt+F4 pressed - closing application");
                e.Handled = false; // Allow the close
            }
        }
    }
}
