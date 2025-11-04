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

        private CameraService() { }

        public async Task InitializeAsync(int cameraIndex = 0)
        {
            if (_capture != null || _isInitializing) return;

            _isInitializing = true;

            await Task.Run(() =>
            {
                _capture = new VideoCapture(cameraIndex);

                if (!_capture.IsOpened())
                {
                    Console.WriteLine($"Error: Camera at index {cameraIndex} could not be opened.");
                    _isInitializing = false;
                    return;
                }

                // Set resolution
                _capture.Set(VideoCaptureProperties.FrameWidth, 1920);
                _capture.Set(VideoCaptureProperties.FrameHeight, 1080);

                // Warm up camera by reading a few frames
                for (int i = 0; i < 5; i++)
                {
                    using var warmupFrame = new Mat();
                    _capture.Read(warmupFrame);
                }
            });

            // Start timer on UI thread
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
                _timer.Tick += (s, e) => CaptureAndRaiseFrame();
                _timer.Start();

                IsReady = true;
                _isInitializing = false;
                CameraInitialized?.Invoke();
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

        public void Stop()
        {
            _timer?.Stop();
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
            IsReady = false;
        }
    }
}