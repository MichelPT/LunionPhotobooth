// Services/CameraService.cs
using PhotoboothApp.Extensions;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using System;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PhotoboothApp.Services
{
    public class CameraService
    {
        public static CameraService Instance { get; } = new CameraService();

        private VideoCapture? _capture;
        private DispatcherTimer? _timer;
        private bool _isInitializing = false;

        public bool IsReady { get; private set; }
        public event Action<BitmapSource>? FrameReady;
        public event Action? CameraInitialized;
        
        // Progress tracking properties
        public event Action<string>? InitializationProgress;
        public string InitializationStatus { get; private set; } = "Not started";

        // Logger context for service
        private readonly object _loggerContext = new object();

        private CameraService()
        {
            _loggerContext.LogInfo("CameraService instance created");
        }

        public async Task InitializeAsync(int cameraIndex = 0)
        {
            if (_capture != null || _isInitializing) 
            {
                _loggerContext.LogWarning("Camera already initialized or initializing");
                return;
            }

            _isInitializing = true;
            UpdateProgress("Starting camera initialization...");
            _loggerContext.LogInfo($"📹 Initializing camera at index {cameraIndex}");

            await Task.Run(() =>
            {
                try
                {
                    UpdateProgress($"Opening camera at index {cameraIndex}...");
                    _capture = new VideoCapture(cameraIndex);

                    if (!_capture.IsOpened())
                    {
                        UpdateProgress($"❌ Error: Camera at index {cameraIndex} could not be opened");
                        _loggerContext.LogError($"Camera at index {cameraIndex} could not be opened");
                        _isInitializing = false;
                        return;
                    }

                    UpdateProgress("Setting camera resolution...");
                    _loggerContext.LogInfo("Setting camera resolution to 1920x1080");
                    // Set resolution
                    _capture.Set(VideoCaptureProperties.FrameWidth, 1920);
                    _capture.Set(VideoCaptureProperties.FrameHeight, 1080);

                    UpdateProgress("Warming up camera...");
                    _loggerContext.LogInfo("Warming up camera (3 frames)...");
                    // Reduced warmup frames from 5 to 3 and removed sleep
                    for (int i = 0; i < 3; i++)
                    {
                        using var warmupFrame = new Mat();
                        _capture.Read(warmupFrame);
                    }

                    UpdateProgress("Camera hardware initialized");
                    _loggerContext.LogInfo("✅ Camera hardware initialized");
                }
                catch (Exception ex)
                {
                    UpdateProgress($"❌ Exception during camera init: {ex.Message}");
                    _loggerContext.LogError("Exception during camera initialization", ex);
                    _isInitializing = false;
                    throw;
                }
            });

            // Start timer on UI thread
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    UpdateProgress("Starting frame capture...");
                    _loggerContext.LogInfo("Starting frame capture timer @ 30fps");
                    _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; // ~30 FPS
                    _timer.Tick += (s, e) => CaptureAndRaiseFrame();
                    _timer.Start();

                    IsReady = true;
                    _isInitializing = false;
                    
                    UpdateProgress("✅ Camera ready");
                    _loggerContext.LogInfo("✅ Camera initialization complete and ready");
                    _loggerContext.LogSessionEvent("CameraInitialized", $"Index: {cameraIndex}, Resolution: 1920x1080");
                
                    CameraInitialized?.Invoke();
                }
                catch (Exception ex)
                {
                    UpdateProgress($"❌ Error starting timer: {ex.Message}");
                    _loggerContext.LogError("Error starting camera timer", ex);
                    _isInitializing = false;
                    throw;
                }
            });
        }

        private void CaptureAndRaiseFrame()
        {
            if (_capture == null) return;

            using var frame = new Mat();
            if (_capture.Read(frame) && !frame.Empty())
            {
                Cv2.Flip(frame, frame, FlipMode.Y);
                var bmp = frame.ToWriteableBitmap();
                bmp.Freeze();
                FrameReady?.Invoke(bmp);
            }
        }

        private void UpdateProgress(string status)
        {
            InitializationStatus = status;
            _loggerContext.LogInfo($"[CameraService] {status}");
            InitializationProgress?.Invoke(status);
        }

        public void Stop()
        {
            _loggerContext.LogInfo("Stopping camera service");
            _timer?.Stop();
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
            IsReady = false;
            UpdateProgress("Camera stopped");
            _loggerContext.LogInfo("✅ Camera stopped and resources released");
        }
    }
}