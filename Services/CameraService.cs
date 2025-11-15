// Services/CameraService.cs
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
        
        // ✅ Progress tracking properties
        public event Action<string>? InitializationProgress;
        public string InitializationStatus { get; private set; } = "Not started";

        private CameraService() { }

        public async Task InitializeAsync(int cameraIndex = 0)
        {
            if (_capture != null || _isInitializing) 
            {
                Console.WriteLine("Camera already initialized or initializing");
                return;
            }

            _isInitializing = true;
            UpdateProgress("Starting camera initialization...");

            await Task.Run(() =>
            {
                try
                {
                    UpdateProgress($"Opening camera at index {cameraIndex}...");
                    _capture = new VideoCapture(cameraIndex);

                    if (!_capture.IsOpened())
                    {
                        UpdateProgress($"❌ Error: Camera at index {cameraIndex} could not be opened");
                        Console.WriteLine($"Error: Camera at index {cameraIndex} could not be opened.");
                        _isInitializing = false;
                        return;
                    }

                    UpdateProgress("Setting camera resolution...");
                    // Set resolution
                    _capture.Set(VideoCaptureProperties.FrameWidth, 1920);
                    _capture.Set(VideoCaptureProperties.FrameHeight, 1080);

                    UpdateProgress("Warming up camera...");
                    // ✅ OPTIMIZED: Reduced warmup frames from 5 to 3 and removed sleep
                    // Most cameras are ready after 2-3 frames
                    for (int i = 0; i < 3; i++)
                    {
                        using var warmupFrame = new Mat();
                        _capture.Read(warmupFrame);
                        // No sleep needed - camera driver handles buffering
                    }

                    UpdateProgress("Camera hardware initialized");
                }
                catch (Exception ex)
                {
                    UpdateProgress($"❌ Exception during camera init: {ex.Message}");
                    Console.WriteLine($"Exception during camera initialization: {ex.Message}");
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
                    _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; // ~30 FPS
                    _timer.Tick += (s, e) => CaptureAndRaiseFrame();
                    _timer.Start();

                    IsReady = true;
                    _isInitializing = false;
                    
                    UpdateProgress("✅ Camera ready");
                    Console.WriteLine("✅ Camera initialization complete and ready");
                
                    CameraInitialized?.Invoke();
                }
                catch (Exception ex)
                {
                    UpdateProgress($"❌ Error starting timer: {ex.Message}");
                    Console.WriteLine($"Error starting camera timer: {ex.Message}");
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
            Console.WriteLine($"[CameraService] {status}");
            InitializationProgress?.Invoke(status);
        }

        public void Stop()
        {
            _timer?.Stop();
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
            IsReady = false;
            UpdateProgress("Camera stopped");
        }
    }
}