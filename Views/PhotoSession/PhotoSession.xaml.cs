using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using PhotoboothApp.Extensions;
using PhotoboothApp.Services;
using PhotoboothApp.Views.Edit;
using PhotoboothApp.Views.SelectFrame;

namespace PhotoboothApp.Views.PhotoSession
{
    // Enhanced classes for JSON with shape support
    public class FrameLayout
    {
        public int PhotosTake { get; set; }
        public SlotData[] Slots { get; set; } = Array.Empty<SlotData>();
    }

    public class SlotData
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public string ShapeType { get; set; } = "Rectangle";
        public double[]? Points { get; set; }
        public double Rotation { get; set; } = 0;
    }

    public class PhotoSlot : INotifyPropertyChanged
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double OriginalX { get; set; }
        public double OriginalY { get; set; }
        public double OriginalWidth { get; set; }
        public double OriginalHeight { get; set; }

        // Shape properties
        public string ShapeType { get; set; } = "Rectangle";
        public double[] OriginalPoints { get; set; } = Array.Empty<double>();
        public double[] ScaledPoints { get; set; } = Array.Empty<double>();
        public double Rotation { get; set; } = 0;

        private BitmapSource? _content;
        public BitmapSource? Content
        {
            get => _content;
            set
            {
                _content = value;
                OnPropertyChanged(nameof(Content));
            }
        }

        private BitmapSource? _maskedContent;
        public BitmapSource? MaskedContent
        {
            get => _maskedContent;
            set
            {
                _maskedContent = value;
                OnPropertyChanged(nameof(MaskedContent));
            }
        }

        private BitmapSource? _originalCameraPhoto;
        public BitmapSource? OriginalCameraPhoto
        {
            get => _originalCameraPhoto;
            set
            {
                _originalCameraPhoto = value;
                OnPropertyChanged(nameof(OriginalCameraPhoto));
            }
        }

        private bool _isFilled = false;
        public bool IsFilled
        {
            get => _isFilled;
            set
            {
                _isFilled = value;
                OnPropertyChanged(nameof(IsFilled));
            }
        }

        private bool _isSelected = false;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public int SlotIndex { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class PhotoSessionView : Page
    {
        private readonly FrameModel _selectedFrame;
        private DispatcherTimer? _countdownTimer;
        private int _countdownValue;
        private int _photosTaken = 0;
        private int _totalPhotos = 3;
        private BitmapSource? _latestCameraFrame;
        private PhotoSlot? _selectedSlotForRetake;
        private bool _isWaitingForStart = true;

        // Variable to hold the reusable memory buffer
        private WriteableBitmap? _livePreviewBitmap;
        public ObservableCollection<PhotoSlot> PhotoSlots { get; set; } = new();
        public FrameModel SelectedFrame => _selectedFrame;

        private bool _isCameraFeedActive = false;
        private DispatcherTimer? _previewTimer;

        // ✅ NEW: Timer expiration tracking
        private bool _isTimerExpired = false;

        // ✅ NEW: Cancellation token for async operations
        private CancellationTokenSource? _operationCancellation;

        // ✅ NEW: Track if we're in the middle of saving
        private bool _isSaving = false;

        public PhotoSessionView(FrameModel selectedFrame)
        {
            InitializeComponent();
            _selectedFrame = selectedFrame;
            this.DataContext = this;
            this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;
            this.SizeChanged += Page_SizeChanged;

            this.LogInfo(
                $"📸 PhotoSessionView created for frame: {Path.GetFileName(selectedFrame.ImageFilePath)}"
            );
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                this.LogInfo("📸 PhotoSessionView loading...");

                ShowLoadingOverlay();
                StartSpinnerAnimation();

                FramePreviewImage.InvalidateMeasure();
                LoadLayoutFromJson();

                // Wait for camera if not ready yet
                if (!CameraService.Instance.IsReady)
                {
                    this.LogInfo("⏳ Camera not ready yet, waiting...");
                    MessageText.Text = "Initializing camera, please wait...";
                    MessageText.Visibility = Visibility.Visible;
                    StartButton.IsEnabled = false;

                    Action? cameraReadyHandler = null;
                    cameraReadyHandler = () =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            this.LogInfo("✅ Camera ready, enabling start button");
                            MessageText.Text = "Click the \"Start\" button to take a photo.";
                            StartButton.IsEnabled = true;
                        });

                        if (cameraReadyHandler != null)
                        {
                            CameraService.Instance.CameraInitialized -= cameraReadyHandler;
                        }
                    };
                    CameraService.Instance.CameraInitialized += cameraReadyHandler;
                }

                CameraService.Instance.FrameReady += OnFrameReady;
                _isCameraFeedActive = true;

                SessionManager.TimerTick += OnSessionTimerTick;
                OnSessionTimerTick(SessionManager.GetRemainingTime());

                // ✅ NEW: Subscribe to timer expiration
                SessionManager.TimerExpired += OnSessionTimerExpired;

                // ✅ NEW: Check if timer already expired
                if (SessionManager.IsTimerExpired)
                {
                    this.LogWarning("⏰ Timer already expired when PhotoSessionView loaded");
                    _isTimerExpired = true;
                    HandleTimerExpiration();
                }

                StartButton.Visibility = Visibility.Visible;
                ActionButtonsPanel.Visibility = Visibility.Collapsed;
                MessageText.Text = "Click the \"Start\" button to take a photo.";
                MessageText.Visibility = Visibility.Visible;

                InitializePageAsync();
            }
            catch (Exception ex)
            {
                this.LogInfo($"❌ CRITICAL: Error in PhotoSessionView Page_Loaded: {ex.Message}");
                this.LogInfo($"   Stack trace: {ex.StackTrace}");
                //MessageBox.Show($"Failed to load photo session: {ex.Message}\n\nReturning to frame selection.",
                //    "Error", MessageBoxButton.OK, MessageBoxImage.Error);

                try
                {
                    NavigationService?.GoBack();
                }
                catch
                {
                    NavigationService?.Navigate(new Views.Idle.IdleView());
                }
            }
        }

        // ✅ NEW: Handle timer expiration
        private void OnSessionTimerExpired()
        {
            Dispatcher.Invoke(() =>
            {
                if (!_isTimerExpired) // Prevent double-handling
                {
                    HandleTimerExpiration();
                }
            });
        }

        private async void HandleTimerExpiration()
        {
            _isTimerExpired = true;

            this.LogInfo("⏰ PhotoSessionView: Timer expired");
            this.LogInfo($"   Photos taken: {_photosTaken} / {_totalPhotos}");
            this.LogInfo($"   Current state: {(_isWaitingForStart ? "Waiting" : "Active")}");

            try
            {
                // Cancel any ongoing operations
                _operationCancellation?.Cancel();
                _countdownTimer?.Stop();
                _previewTimer?.Stop();

                // Disable all buttons
                if (StartButton != null)
                    StartButton.IsEnabled = false;
                if (RetakeButton != null)
                    RetakeButton.IsEnabled = false;
                if (NextButton != null)
                    NextButton.IsEnabled = false;

                // ✅ Proceed with whatever photos were captured (even if incomplete)
                if (_photosTaken > 0)
                {
                    this.LogInfo(
                        $"✅ Timer expired with {_photosTaken}/{_totalPhotos} photos - proceeding anyway"
                    );

                    MessageBox.Show(
                        $"⏰ Session time expired!\n\n{_photosTaken} of {_totalPhotos} photos captured.\n\nProceeding to print...",
                        "Session Timeout",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    try
                    {
                        // Attempt to save and proceed
                        string? finalImagePath = await CreateAndSaveFinalImageAsync();

                        if (!string.IsNullOrEmpty(finalImagePath) && NavigationService != null)
                        {
                            // Success - navigate to SendAndPrint
                            NavigationService.Navigate(
                                new Views.SendAndPrint.SendAndPrintView(finalImagePath)
                            );
                        }
                        else
                        {
                            // Save failed - attempt page refresh
                            this.LogWarning(
                                "⚠️ Save failed during timer expiration - attempting page refresh"
                            );

                            MessageBox.Show(
                                "Failed to save photos. The session will be refreshed so you can try again.",
                                "Save Error",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning
                            );

                            // Refresh the page by navigating to a new PhotoSessionView instance
                            if (NavigationService != null)
                            {
                                try
                                {
                                    NavigationService.Navigate(
                                        new PhotoSessionView(_selectedFrame)
                                    );
                                    this.LogInfo(
                                        "✅ Successfully refreshed PhotoSessionView after save failure"
                                    );
                                }
                                catch (Exception refreshEx)
                                {
                                    this.LogError("Failed to refresh PhotoSessionView", refreshEx);
                                    NavigationService.Navigate(new Views.Idle.IdleView());
                                }
                            }
                        }
                    }
                    catch (Exception saveEx)
                    {
                        // Error during save operation - refresh the page
                        this.LogError(
                            "Error saving incomplete session after timer expiration",
                            saveEx
                        );

                        MessageBox.Show(
                            $"Error saving photos: {saveEx.Message}\n\nThe session will be refreshed.",
                            "Save Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );

                        // Attempt to refresh the page
                        try
                        {
                            if (NavigationService != null)
                            {
                                NavigationService.Navigate(new PhotoSessionView(_selectedFrame));
                                this.LogInfo(
                                    "✅ Successfully refreshed PhotoSessionView after exception"
                                );
                            }
                        }
                        catch (Exception refreshEx)
                        {
                            this.LogError(
                                "Failed to refresh PhotoSessionView after exception",
                                refreshEx
                            );
                            NavigationService?.Navigate(new Views.Idle.IdleView());
                        }
                    }
                }
                else
                {
                    // No photos captured at all - abort session
                    this.LogWarning("Timer expired with no photos captured - returning to idle");

                    MessageBox.Show(
                        "⏰ Session time expired!\n\nNo photos were captured.\n\nReturning to start.",
                        "Session Timeout",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );

                    NavigationService?.Navigate(new Views.Idle.IdleView());
                }
            }
            catch (Exception ex)
            {
                // Catastrophic error - try to recover gracefully
                this.LogError("CRITICAL: Error during timer expiration handling", ex);

                MessageBox.Show(
                    $"A critical error occurred: {ex.Message}\n\nAttempting to refresh the session...",
                    "Critical Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );

                // Final attempt to refresh or go to idle
                try
                {
                    if (NavigationService != null)
                    {
                        NavigationService.Navigate(new PhotoSessionView(_selectedFrame));
                        this.LogInfo("✅ Recovered from critical error via page refresh");
                    }
                }
                catch
                {
                    // Last resort - go to idle
                    NavigationService?.Navigate(new Views.Idle.IdleView());
                }
            }
        }

        private async void InitializePageAsync()
        {
            try
            {
                await Task.Delay(500);
                await Dispatcher.InvokeAsync(
                    () => { },
                    System.Windows.Threading.DispatcherPriority.Loaded
                );
                await Task.Delay(200);

                await Dispatcher.InvokeAsync(
                    () =>
                    {
                        if (StartButton != null && !_isTimerExpired)
                        {
                            StartButton.IsEnabled = true;
                            StartButton.Focus();
                            this.LogInfo("✅ Start button enabled and ready");
                        }
                    },
                    System.Windows.Threading.DispatcherPriority.Input
                );

                HideLoadingOverlay();
                StopSpinnerAnimation();
                this.LogInfo("✅ PhotoSession page fully initialized and ready");
            }
            catch (Exception ex)
            {
                this.LogError("Error during initialization", ex);
                HideLoadingOverlay();
                StopSpinnerAnimation();
            }
        }

        private void ShowLoadingOverlay()
        {
            if (LoadingOverlay != null)
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                this.LogInfo("🔄 Loading overlay shown");
            }
        }

        private void HideLoadingOverlay()
        {
            if (LoadingOverlay != null)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                this.LogInfo("✅ Loading overlay hidden");
            }
        }

        private void StartSpinnerAnimation()
        {
            try
            {
                var storyboard =
                    this.FindResource("SpinAnimation") as System.Windows.Media.Animation.Storyboard;
                storyboard?.Begin(this, true);
            }
            catch (Exception ex)
            {
                this.LogWarning($"Failed to start spinner: {ex.Message}");
            }
        }

        private void StopSpinnerAnimation()
        {
            try
            {
                var storyboard =
                    this.FindResource("SpinAnimation") as System.Windows.Media.Animation.Storyboard;
                storyboard?.Stop(this);
            }
            catch (Exception ex)
            {
                this.LogWarning($"Failed to stop spinner: {ex.Message}");
            }
        }

        private void OnFrameReady(BitmapSource frame)
        {
            try
            {
                _latestCameraFrame = frame;
                CameraFeedImage.Source = frame;
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error in OnFrameReady: {ex.Message}");
            }
        }

        //private void OnFrameReady(BitmapSource frame)
        //{
        //    // Ensure we are on the UI thread for rendering
        //    Dispatcher.Invoke(() =>
        //    {
        //        try
        //        {
        //            // 1. Keep a reference for capture/processing logic
        //            _latestCameraFrame = frame;

        //            // 2. Initialize the WriteableBitmap ONLY ONCE (or if size changes)
        //            if (_livePreviewBitmap == null ||
        //                _livePreviewBitmap.PixelWidth != frame.PixelWidth ||
        //                _livePreviewBitmap.PixelHeight != frame.PixelHeight)
        //            {
        //                _livePreviewBitmap = new WriteableBitmap(
        //                    frame.PixelWidth,
        //                    frame.PixelHeight,
        //                    frame.DpiX,
        //                    frame.DpiY,
        //                    frame.Format,
        //                    frame.Palette);

        //                // Assign to the Image control only once
        //                CameraFeedImage.Source = _livePreviewBitmap;
        //                this.LogInfo($"✅ Initialized WriteableBitmap buffer: {frame.PixelWidth}x{frame.PixelHeight}");
        //            }

        //            // 3. Copy pixels directly into memory (Zero Allocation)
        //            _livePreviewBitmap.Lock();

        //            // Copy data from the incoming frame to our reusable buffer
        //            frame.CopyPixels(
        //                new Int32Rect(0, 0, frame.PixelWidth, frame.PixelHeight),
        //                _livePreviewBitmap.BackBuffer,
        //                _livePreviewBitmap.BackBufferStride * frame.PixelHeight,
        //                _livePreviewBitmap.BackBufferStride);

        //            // Tell WPF which part of the image changed (all of it)
        //            _livePreviewBitmap.AddDirtyRect(new Int32Rect(0, 0, frame.PixelWidth, frame.PixelHeight));

        //            _livePreviewBitmap.Unlock();
        //        }
        //        catch (Exception ex)
        //        {
        //            // Don't log every single frame error to avoid spamming logs if something breaks
        //            // Just output to debug console
        //            System.Diagnostics.Debug.WriteLine($"Preview Error: {ex.Message}");
        //        }
        //    }, System.Windows.Threading.DispatcherPriority.Render); // Priority Render ensures smooth video
        //}

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📸 PhotoSessionView unloading...");

            try
            {
                // Cancel any ongoing operations
                _operationCancellation?.Cancel();
                _operationCancellation?.Dispose();
                _operationCancellation = null;

                CameraService.Instance.FrameReady -= OnFrameReady;
                _isCameraFeedActive = false;

                SessionManager.TimerTick -= OnSessionTimerTick;
                SessionManager.TimerExpired -= OnSessionTimerExpired;

                _countdownTimer?.Stop();
                _previewTimer?.Stop();
                _latestCameraFrame = null;

                this.LogInfo("✅ PhotoSessionView unloaded successfully");
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error during PhotoSessionView unload: {ex.Message}");
            }
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
                });
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error updating timer: {ex.Message}");
            }
        }

        private void Page_SizeChanged(object sender, SizeChangedEventArgs e) =>
            LoadLayoutFromJson();

        private void LoadLayoutFromJson()
        {
            try
            {
                if (
                    string.IsNullOrEmpty(_selectedFrame.LayoutPath)
                    || !File.Exists(_selectedFrame.LayoutPath)
                    || _selectedFrame.TemplatePath == null
                )
                {
                    this.LogWarning("⚠️ Invalid layout configuration");
                    return;
                }

                string jsonContent = File.ReadAllText(_selectedFrame.LayoutPath);
                var layout = JsonSerializer.Deserialize<FrameLayout>(
                    jsonContent,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );

                if (layout != null)
                {
                    _totalPhotos = layout.PhotosTake > 0 ? layout.PhotosTake : layout.Slots.Length;

                    PhotoSlots.Clear();
                    double originalFrameWidth = _selectedFrame.TemplatePath.PixelWidth;
                    double originalFrameHeight = _selectedFrame.TemplatePath.PixelHeight;

                    Dispatcher.InvokeAsync(
                        () =>
                        {
                            var container = FramePreviewImage.Parent as FrameworkElement;
                            if (container == null)
                                return;

                            double displayedWidth = container.ActualWidth;
                            double displayedHeight = container.ActualHeight;

                            if (displayedWidth > 0 && displayedHeight > 0)
                            {
                                double scaleX = displayedWidth / originalFrameWidth;
                                double scaleY = displayedHeight / originalFrameHeight;
                                double scale = Math.Min(scaleX, scaleY);
                                double scaledFrameWidth = originalFrameWidth * scale;
                                double scaledFrameHeight = originalFrameHeight * scale;
                                double offsetX = (displayedWidth - scaledFrameWidth) / 2;
                                double offsetY = (displayedHeight - scaledFrameHeight) / 2;

                                for (int i = 0; i < layout.Slots.Length; i++)
                                {
                                    var slotData = layout.Slots[i];

                                    double[] scaledPoints = Array.Empty<double>();
                                    if (slotData.Points != null && slotData.Points.Length > 0)
                                    {
                                        scaledPoints = new double[slotData.Points.Length];
                                        for (int j = 0; j < slotData.Points.Length; j += 2)
                                        {
                                            scaledPoints[j] =
                                                (slotData.Points[j] * scale) + offsetX;
                                            scaledPoints[j + 1] =
                                                (slotData.Points[j + 1] * scale) + offsetY;
                                        }
                                    }

                                    double topLeftX = slotData.X;
                                    double topLeftY = slotData.Y;

                                    PhotoSlots.Add(
                                        new PhotoSlot
                                        {
                                            SlotIndex = i,
                                            ShapeType = slotData.ShapeType ?? "Rectangle",
                                            OriginalX = topLeftX,
                                            OriginalY = topLeftY,
                                            OriginalWidth = slotData.Width,
                                            OriginalHeight = slotData.Height,
                                            OriginalPoints =
                                                slotData.Points ?? Array.Empty<double>(),
                                            Rotation = slotData.Rotation,
                                            X = (topLeftX * scale) + offsetX,
                                            Y = (topLeftY * scale) + offsetY,
                                            Width = slotData.Width * scale,
                                            Height = slotData.Height * scale,
                                            ScaledPoints = scaledPoints,
                                        }
                                    );

                                    this.LogInfo(
                                        $"📐 Slot {i + 1}: TopLeft=({topLeftX:F1}, {topLeftY:F1}) Size={slotData.Width:F1}x{slotData.Height:F1} Rotation={slotData.Rotation:F1}°"
                                    );
                                }
                            }
                        },
                        DispatcherPriority.ContextIdle
                    );
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error loading layout", ex);
                MessageBox.Show(
                    $"Error loading frame layout: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            // ✅ Check timer expiration
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Start button blocked - timer expired");
                return;
            }

            if (!_isWaitingForStart)
            {
                this.LogWarning("⚠️ Start button clicked but not waiting for start");
                return;
            }

            if (!StartButton.IsEnabled)
            {
                this.LogWarning("⚠️ Start button clicked but button is disabled");
                return;
            }

            this.LogUserAction("ButtonClicked", "StartButton");
            this.LogInfo("✅ Start button clicked - starting countdown");
            StartCountdownForCapture();
            e.Handled = true;
        }

        private void StartButton_TouchDown(object sender, TouchEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Start button touch blocked - timer expired");
                return;
            }

            if (!_isWaitingForStart)
            {
                this.LogWarning("⚠️ Start button touched but not waiting for start");
                return;
            }

            if (!StartButton.IsEnabled)
            {
                this.LogWarning("⚠️ Start button touched but button is disabled");
                return;
            }

            this.LogUserAction("ButtonTouched", "StartButton");
            this.LogInfo("✅ Start button touched - starting countdown");
            StartCountdownForCapture();
            e.Handled = true;
        }

        private void StartCountdownForCapture()
        {
            try
            {
                _isWaitingForStart = false;
                StartButton.IsEnabled = false;
                _countdownValue = 3;
                MessageText.Text = "Get ready!";
                MessageText.Visibility = Visibility.Visible;

                PhotoSlot? targetSlot =
                    _selectedSlotForRetake ?? PhotoSlots.FirstOrDefault(s => !s.IsFilled);
                if (targetSlot != null)
                {
                    _previewTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(33),
                    };
                    _previewTimer.Tick += async (s, args) => // Make async
                    {
                        try
                        {
                            if (_latestCameraFrame != null)
                            {
                                // Clone explicitly on UI thread because Bitmaps can't be accessed across threads unless frozen
                                var frameToProcess = _latestCameraFrame.Clone();
                                frameToProcess.Freeze(); // Freeze so background thread can use it

                                // Run heavy OpenCV math on background thread

                                var (processed, masked) = await Task.Run(() =>
                                {
                                    var p = ProcessImageForSlot(frameToProcess, targetSlot);
                                    p.Freeze();
                                    var m = ApplyShapeMask(p, targetSlot);
                                    m.Freeze();
                                    return (p, m);
                                });

                                // Update UI
                                targetSlot.Content = processed;
                                targetSlot.MaskedContent = masked;
                            }
                        }
                        catch (Exception ex)
                        { /* Log */
                        }
                    };
                    _previewTimer.Start();

                    Task.Delay(1000)
                        .ContinueWith(_ =>
                        {
                            Dispatcher.Invoke(() =>
                            {
                                _countdownTimer = new DispatcherTimer
                                {
                                    Interval = TimeSpan.FromSeconds(1),
                                };
                                _countdownTimer.Tick += async (s, e) =>
                                {
                                    try
                                    {
                                        if (_countdownValue > 0)
                                        {
                                            MessageText.Text = _countdownValue.ToString();
                                            _countdownValue--;
                                        }
                                        else
                                        {
                                            _countdownTimer?.Stop();
                                            _previewTimer?.Stop();
                                            MessageText.Text = "CHEESE!";
                                            CapturePhoto();
                                            await Task.Delay(500);
                                            CheckPhotoSessionStatus();
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        this.LogError("Error in countdown", ex);
                                        _countdownTimer?.Stop();
                                        _previewTimer?.Stop();
                                        MessageText.Text = "Error occurred. Please try again.";
                                        _isWaitingForStart = true;
                                        StartButton.IsEnabled = true;
                                    }
                                };
                                _countdownTimer.Start();
                            });
                        });
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error starting countdown", ex);
                MessageBox.Show(
                    $"Error starting capture: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                _isWaitingForStart = true;
                StartButton.IsEnabled = true;
            }
        }

        private void CapturePhoto()
        {
            try
            {
                if (_latestCameraFrame == null)
                {
                    this.LogWarning("❌ No camera frame available");
                    return;
                }

                PhotoSlot? slotToFill;
                bool isRetake = false;

                if (_selectedSlotForRetake != null)
                {
                    slotToFill = _selectedSlotForRetake;
                    isRetake = _selectedSlotForRetake.IsFilled;
                    _selectedSlotForRetake = null;
                }
                else
                {
                    slotToFill = PhotoSlots.FirstOrDefault(s => !s.IsFilled);
                }

                if (slotToFill == null)
                {
                    this.LogWarning("❌ No slot available to fill");
                    return;
                }

                var originalFrame = _latestCameraFrame.Clone();
                originalFrame.Freeze();

                var processedImage = ProcessImageForSlot(_latestCameraFrame, slotToFill);
                processedImage.Freeze();

                var maskedImage = ApplyShapeMask(processedImage, slotToFill);
                maskedImage.Freeze();

                slotToFill.OriginalCameraPhoto = originalFrame;
                slotToFill.Content = processedImage;
                slotToFill.MaskedContent = maskedImage;

                if (!isRetake && !slotToFill.IsFilled)
                {
                    _photosTaken++;
                }

                slotToFill.IsFilled = true;

                this.LogInfo(
                    $"📸 Photo captured for slot {slotToFill.SlotIndex + 1}: Original {originalFrame.PixelWidth}x{originalFrame.PixelHeight}, Cropped {processedImage.PixelWidth}x{processedImage.PixelHeight}"
                );
            }
            catch (Exception ex)
            {
                this.LogError("Error capturing photo", ex);
                MessageBox.Show(
                    $"Error capturing photo: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private BitmapSource ProcessImageForSlot(BitmapSource source, PhotoSlot slot)
        {
            double slotAspectRatio = slot.OriginalWidth / slot.OriginalHeight;
            return CropToAspectRatio(source, slotAspectRatio);
        }

        private BitmapSource CropToAspectRatio(BitmapSource source, double targetAspectRatio)
        {
            double sourceAspectRatio = (double)source.PixelWidth / source.PixelHeight;

            int cropX = 0,
                cropY = 0,
                cropWidth = source.PixelWidth,
                cropHeight = source.PixelHeight;

            if (sourceAspectRatio > targetAspectRatio)
            {
                cropWidth = (int)(source.PixelHeight * targetAspectRatio);
                cropX = (source.PixelWidth - cropWidth) / 2;
            }
            else if (sourceAspectRatio < targetAspectRatio)
            {
                cropHeight = (int)(source.PixelWidth / targetAspectRatio);
                cropY = (source.PixelHeight - cropHeight) / 2;
            }

            cropX = Math.Max(0, Math.Min(cropX, source.PixelWidth - 1));
            cropY = Math.Max(0, Math.Min(cropY, source.PixelHeight - 1));
            cropWidth = Math.Min(cropWidth, source.PixelWidth - cropX);
            cropHeight = Math.Min(cropHeight, source.PixelHeight - cropY);

            var croppedBitmap = new CroppedBitmap(
                source,
                new Int32Rect(cropX, cropY, cropWidth, cropHeight)
            );
            return croppedBitmap;
        }

        // private BitmapSource ApplyShapeMask(BitmapSource source, PhotoSlot slot)
        // {
        //     try
        //     {
        //         Mat srcMat = BitmapSourceConverter.ToMat(source);
        //         Mat mask = Mat.Zeros(srcMat.Rows, srcMat.Cols, MatType.CV_8UC1);

        //         switch (slot.ShapeType.ToLower())
        //         {
        //             case "circle":
        //                 ApplyCircleMask(mask, slot);
        //                 break;
        //             case "ellipse":
        //             case "oval":
        //                 ApplyEllipseMask(mask, slot);
        //                 break;
        //             case "polygon":
        //             case "trapezoid":
        //             case "trapesium":
        //             case "irregular":
        //                 ApplyPolygonMask(mask, slot);
        //                 break;
        //             case "rectangle":
        //             default:
        //                 ApplyRectangleMask(mask, slot);
        //                 break;
        //         }

        //         Mat result = new Mat();
        //         srcMat.CopyTo(result, mask);

        //         Mat[] channels = result.Split();
        //         Mat[] rgbaChannels;

        //         if (channels.Length == 3)
        //         {
        //             rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
        //             Cv2.Merge(rgbaChannels, result);
        //         }

        //         BitmapSource resultBitmap = BitmapSourceConverter.ToBitmapSource(result);

        //         srcMat.Dispose();
        //         mask.Dispose();
        //         result.Dispose();
        //         foreach (var ch in channels)
        //             ch.Dispose();
        //         // ✅ NEW: Force GC on low-memory systems
        //         if (GC.GetTotalMemory(false) > 400_000_000) // 400 MB threshold
        //         {
        //             GC.Collect(1, GCCollectionMode.Optimized);
        //         }

        //         return resultBitmap;
        //     }
        //     catch (Exception ex)
        //     {
        //         this.LogError("Error applying mask", ex);
        //         return source;
        //     }
        // }
        private BitmapSource ApplyShapeMask(BitmapSource source, PhotoSlot slot)
        {
            Mat? srcMat = null;
            Mat? mask = null;
            Mat? result = null;
            Mat[]? channels = null;

            try
            {
                srcMat = BitmapSourceConverter.ToMat(source);
                mask = Mat.Zeros(srcMat.Rows, srcMat.Cols, MatType.CV_8UC1);

                switch (slot.ShapeType.ToLower())
                {
                    case "circle":
                        ApplyCircleMask(mask, slot);
                        break;
                    case "ellipse":
                    case "oval":
                        ApplyEllipseMask(mask, slot);
                        break;
                    case "polygon":
                    case "trapezoid":
                    case "trapesium":
                    case "irregular":
                        ApplyPolygonMask(mask, slot);
                        break;
                    case "rectangle":
                    default:
                        ApplyRectangleMask(mask, slot);
                        break;
                }

                result = new Mat();
                srcMat.CopyTo(result, mask);

                channels = result.Split();
                Mat[] rgbaChannels;

                if (channels.Length == 3)
                {
                    rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
                    Cv2.Merge(rgbaChannels, result);
                }

                BitmapSource resultBitmap = BitmapSourceConverter.ToBitmapSource(result);
                resultBitmap.Freeze();

                return resultBitmap;
            }
            catch (Exception ex)
            {
                this.LogError("Error applying mask", ex);
                return source;
            }
            finally
            {
                // ✅ FIX: Guaranteed cleanup
                srcMat?.Dispose();
                mask?.Dispose();
                result?.Dispose();

                if (channels != null)
                {
                    foreach (var ch in channels)
                    {
                        ch?.Dispose();
                    }
                }
            }
        }

        private void ApplyCircleMask(Mat mask, PhotoSlot slot)
        {
            int centerX = mask.Width / 2;
            int centerY = mask.Height / 2;
            int radius = (int)(Math.Min(mask.Width, mask.Height) / 2);
            Cv2.Circle(mask, new OpenCvSharp.Point(centerX, centerY), radius, Scalar.White, -1);
        }

        private void ApplyEllipseMask(Mat mask, PhotoSlot slot)
        {
            int centerX = mask.Width / 2;
            int centerY = mask.Height / 2;
            int radiusX = mask.Width / 2;
            int radiusY = mask.Height / 2;
            Cv2.Ellipse(
                mask,
                new OpenCvSharp.Point(centerX, centerY),
                new OpenCvSharp.Size(radiusX, radiusY),
                slot.Rotation,
                0,
                360,
                Scalar.White,
                -1
            );
        }

        private void ApplyRectangleMask(Mat mask, PhotoSlot slot)
        {
            Cv2.Rectangle(
                mask,
                new OpenCvSharp.Rect(0, 0, mask.Width, mask.Height),
                Scalar.White,
                -1
            );
        }

        private void ApplyPolygonMask(Mat mask, PhotoSlot slot)
        {
            if (slot.OriginalPoints == null || slot.OriginalPoints.Length < 6)
            {
                ApplyRectangleMask(mask, slot);
                return;
            }

            double scaleX = (double)mask.Width / slot.OriginalWidth;
            double scaleY = (double)mask.Height / slot.OriginalHeight;

            var points = new System.Collections.Generic.List<OpenCvSharp.Point>();
            for (int i = 0; i < slot.OriginalPoints.Length; i += 2)
            {
                int x = (int)((slot.OriginalPoints[i] - slot.OriginalX) * scaleX);
                int y = (int)((slot.OriginalPoints[i + 1] - slot.OriginalY) * scaleY);
                points.Add(new OpenCvSharp.Point(x, y));
            }

            Cv2.FillPoly(mask, new[] { points }, Scalar.White);
        }

        private void CheckPhotoSessionStatus()
        {
            try
            {
                this.LogInfo(
                    $"CheckPhotoSessionStatus: Photos {_photosTaken}/{_totalPhotos}, Filled slots: {PhotoSlots.Count(s => s.IsFilled)}"
                );

                if (_photosTaken >= _totalPhotos)
                {
                    this.LogInfo("✅ All photos taken - enabling retake mode");

                    if (!_isCameraFeedActive)
                    {
                        CameraService.Instance.FrameReady += OnFrameReady;
                        _isCameraFeedActive = true;
                    }

                    foreach (var slot in PhotoSlots)
                    {
                        slot.IsSelected = false;
                    }

                    MessageText.Text =
                        "Select the photo you want to retake,\nthen click the \"Retake\" button to capture it again.";
                    MessageText.Visibility = Visibility.Visible;
                    StartButton.Visibility = Visibility.Collapsed;
                    ActionButtonsPanel.Visibility = Visibility.Visible;
                    _isWaitingForStart = true;
                    _selectedSlotForRetake = null;
                }
                else
                {
                    this.LogInfo($"Need {_totalPhotos - _photosTaken} more photos");

                    MessageText.Text = "Click the \"Start\" button to take a photo.";
                    MessageText.Visibility = Visibility.Visible;
                    StartButton.IsEnabled = true;
                    _isWaitingForStart = true;
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error in CheckPhotoSessionStatus", ex);
            }
        }

        private void PhotoSlot_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            try
            {
                if (e.ChangedButton != System.Windows.Input.MouseButton.Left)
                {
                    this.LogInfo($"Ignoring non-left mouse button: {e.ChangedButton}");
                    return;
                }

                if (_photosTaken < _totalPhotos)
                {
                    this.LogInfo(
                        $"PhotoSlot click ignored - not all photos taken yet ({_photosTaken}/{_totalPhotos})"
                    );
                    return;
                }

                var button = sender as Button;
                if (button == null)
                {
                    this.LogWarning(
                        $"PhotoSlot_MouseDown: Sender is not a Button (type: {sender?.GetType().Name ?? "null"})"
                    );
                    return;
                }

                if (button?.Tag is PhotoSlot slot)
                {
                    if (slot.IsFilled && slot.Content != null)
                    {
                        this.LogUserAction("SlotSelected", $"Slot {slot.SlotIndex + 1}");
                        this.LogInfo($"📸 Slot {slot.SlotIndex + 1} selected for retake");

                        foreach (var s in PhotoSlots)
                        {
                            if (s.IsSelected)
                            {
                                s.IsSelected = false;
                            }
                        }

                        slot.IsSelected = true;
                        _selectedSlotForRetake = slot;

                        if (_isCameraFeedActive)
                        {
                            CameraService.Instance.FrameReady -= OnFrameReady;
                            _isCameraFeedActive = false;
                        }

                        CameraFeedImage.Source = slot.Content;
                        CameraFeedImage.Stretch = Stretch.Uniform;

                        MessageText.Text =
                            $"Photo {slot.SlotIndex + 1} selected.\nClick \"Retake\" to capture it again.";
                        MessageText.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        this.LogWarning(
                            $"Slot {slot.SlotIndex + 1} not valid for selection - IsFilled: {slot.IsFilled}, HasContent: {slot.Content != null}"
                        );
                    }
                }
                else
                {
                    this.LogWarning(
                        $"Button.Tag is not a PhotoSlot (type: {button?.Tag?.GetType().Name ?? "null"})"
                    );
                }

                e.Handled = true;
            }
            catch (Exception ex)
            {
                this.LogError("Error in PhotoSlot_MouseDown", ex);
            }
        }

        private void PhotoSlot_TouchDown(object sender, System.Windows.Input.TouchEventArgs e)
        {
            try
            {
                if (_photosTaken < _totalPhotos)
                {
                    this.LogInfo(
                        $"PhotoSlot touch ignored - not all photos taken yet ({_photosTaken}/{_totalPhotos})"
                    );
                    e.Handled = true;
                    return;
                }

                var button = sender as Button;
                if (button?.Tag is PhotoSlot slot)
                {
                    if (slot.IsFilled && slot.Content != null)
                    {
                        this.LogUserAction("SlotTouched", $"Slot {slot.SlotIndex + 1}");
                        this.LogInfo($"📸 Touch selected slot {slot.SlotIndex + 1}");

                        foreach (var s in PhotoSlots)
                        {
                            s.IsSelected = false;
                        }

                        slot.IsSelected = true;
                        _selectedSlotForRetake = slot;

                        if (_isCameraFeedActive)
                        {
                            CameraService.Instance.FrameReady -= OnFrameReady;
                            _isCameraFeedActive = false;
                        }

                        CameraFeedImage.Source = slot.Content;
                        CameraFeedImage.Stretch = Stretch.Uniform;

                        MessageText.Text =
                            $"Photo {slot.SlotIndex + 1} selected.\nClick \"Retake\" to capture it again.";
                        MessageText.Visibility = Visibility.Visible;
                    }
                }

                e.Handled = true;
            }
            catch (Exception ex)
            {
                this.LogError("Error in PhotoSlot_TouchDown", ex);
            }
        }

        // DEBUG: Test button to verify event system is working
        private void DebugTestButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogInfo(
                $"DEBUG TEST BUTTON CLICKED - Photos: {_photosTaken}/{_totalPhotos}, Slots: {PhotoSlots.Count}, Filled: {PhotoSlots.Count(s => s.IsFilled)}"
            );

            var firstFilledSlot = PhotoSlots.FirstOrDefault(s => s.IsFilled);
            if (firstFilledSlot != null)
            {
                this.LogInfo($"Manually selecting slot {firstFilledSlot.SlotIndex + 1} for debug");

                foreach (var s in PhotoSlots)
                    s.IsSelected = false;
                firstFilledSlot.IsSelected = true;
                _selectedSlotForRetake = firstFilledSlot;

                if (_isCameraFeedActive)
                {
                    CameraService.Instance.FrameReady -= OnFrameReady;
                    _isCameraFeedActive = false;
                }

                CameraFeedImage.Source = firstFilledSlot.Content;
                CameraFeedImage.Stretch = Stretch.Uniform;
                MessageText.Text = $"DEBUG: Slot {firstFilledSlot.SlotIndex + 1} selected manually";
                MessageText.Visibility = Visibility.Visible;
            }
            else
            {
                this.LogWarning("No filled slots found to select");
            }
        }

        private void RetakeButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ✅ Check timer expiration
                if (_isTimerExpired)
                {
                    this.LogWarning("⏰ Retake blocked - timer expired");
                    return;
                }

                this.LogUserAction("ButtonClicked", "RetakeButton");
                this.LogInfo(
                    $"Retake requested for slot: {(_selectedSlotForRetake != null ? $"Slot {_selectedSlotForRetake.SlotIndex + 1}" : "None")}"
                );

                if (_selectedSlotForRetake == null)
                {
                    MessageText.Text = "Please select a photo from the frame first.";
                    MessageText.Visibility = Visibility.Visible;
                    return;
                }

                if (!_isCameraFeedActive)
                {
                    CameraService.Instance.FrameReady += OnFrameReady;
                    _isCameraFeedActive = true;
                }

                ActionButtonsPanel.Visibility = Visibility.Collapsed;
                StartButton.Visibility = Visibility.Visible;
                StartButton.IsEnabled = true;

                MessageText.Text = "Click the \"Start\" button to retake the photo.";
                MessageText.Visibility = Visibility.Visible;
                _isWaitingForStart = true;
            }
            catch (Exception ex)
            {
                this.LogError("Error in RetakeButton_Click", ex);
            }
        }

        private void RetakeButton_TouchDown(object sender, TouchEventArgs e)
        {
            RetakeButton_Click(sender, e);
            e.Handled = true;
        }

        // private async void NextButton_Click(object sender, RoutedEventArgs e)
        // {
        //     try
        //     {
        //         // ✅ Check timer expiration
        //         if (_isTimerExpired)
        //         {
        //             this.LogWarning("⏰ Next blocked - timer expired");
        //             return;
        //         }

        //         // ✅ Prevent double-clicks
        //         if (_isSaving)
        //         {
        //             this.LogWarning("Already saving, ignoring duplicate click");
        //             return;
        //         }

        //         this.LogUserAction("ButtonClicked", "NextButton");
        //         this.LogInfo("Next button clicked - proceeding to save and edit");

        //         _isSaving = true;
        //         ActionButtonsPanel.Visibility = Visibility.Collapsed;
        //         MessageText.Visibility = Visibility.Visible;
        //         MessageText.Text = "Processing...";
        //         await Task.Delay(500);

        //         string? finalImagePath = await CreateAndSaveFinalImageAsync();

        //         if (NavigationService != null && finalImagePath != null)
        //         {
        //             NavigationService.Navigate(new EditView(finalImagePath));
        //         }
        //         else if (finalImagePath == null)
        //         {
        //             _isSaving = false;
        //             ActionButtonsPanel.Visibility = Visibility.Visible;
        //             MessageText.Text = "Failed to save. Please try again.";
        //         }
        //     }
        //     catch (Exception ex)
        //     {
        //         this.LogError("Error in NextButton_Click", ex);
        //         MessageBox.Show(
        //             $"Error proceeding: {ex.Message}",
        //             "Error",
        //             MessageBoxButton.OK,
        //             MessageBoxImage.Error
        //         );
        //         _isSaving = false;
        //         ActionButtonsPanel.Visibility = Visibility.Visible;
        //     }
        // }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_isTimerExpired)
                {
                    this.LogWarning("⏰ Next blocked - timer expired");
                    return;
                }

                if (_isSaving)
                {
                    this.LogWarning("Already saving, ignoring duplicate click");
                    return;
                }

                this.LogUserAction("ButtonClicked", "NextButton");
                this.LogInfo("Next button clicked - proceeding to save and edit");

                _isSaving = true;

                // ✅ FIX: Stop camera preview during save to free memory
                if (_isCameraFeedActive)
                {
                    CameraService.Instance.FrameReady -= OnFrameReady;
                    _isCameraFeedActive = false;
                    this.LogInfo("🎥 Camera preview stopped for save operation");
                }

                ActionButtonsPanel.Visibility = Visibility.Collapsed;
                MessageText.Visibility = Visibility.Visible;
                MessageText.Text = "Processing...";

                // ✅ Force GC before heavy operations
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();

                await Task.Delay(500);

                string? finalImagePath = await CreateAndSaveFinalImageAsync();

                if (NavigationService != null && finalImagePath != null)
                {
                    NavigationService.Navigate(new EditView(finalImagePath));
                }
                else if (finalImagePath == null)
                {
                    _isSaving = false;

                    // ✅ Restart camera if save failed
                    if (!_isCameraFeedActive && _photosTaken >= _totalPhotos)
                    {
                        CameraService.Instance.FrameReady += OnFrameReady;
                        _isCameraFeedActive = true;
                    }

                    ActionButtonsPanel.Visibility = Visibility.Visible;
                    MessageText.Text = "Failed to save. Please try again.";
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error in NextButton_Click", ex);
                MessageBox.Show(
                    $"Error proceeding: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                _isSaving = false;
                ActionButtonsPanel.Visibility = Visibility.Visible;
            }
        }

        private void NextButton_TouchDown(object sender, TouchEventArgs e)
        {
            NextButton_Click(sender, e);
            e.Handled = true;
        }

        private async Task<string?> CreateAndSaveFinalImageAsync()
        {
            try
            {
                if (_selectedFrame.TemplatePath == null)
                {
                    this.LogWarning("❌ Template path is null");
                    return null;
                }

                int templateWidth = _selectedFrame.TemplatePath.PixelWidth;
                int templateHeight = _selectedFrame.TemplatePath.PixelHeight;

                string exportDir = Path.Combine(Directory.GetCurrentDirectory(), "ExportedPhotos");
                string sessionFolder = Path.Combine(
                    exportDir,
                    DateTime.Now.ToString("yyyyMMdd_HHmmss")
                );
                Directory.CreateDirectory(sessionFolder);

                SessionManager.SessionFolderPath = sessionFolder;

                this.LogInfo($"🎨 Creating final composite at {templateWidth}x{templateHeight}");
                var finalImage = RenderFinalImage(templateWidth, templateHeight);

                return await Task.Run(() =>
                {
                    try
                    {
                        string finalPhotoPath = Path.Combine(sessionFolder, "final_with_frame.jpg");
                        SaveBitmapSourceAsJpg(finalImage, finalPhotoPath, 100);

                        SessionManager.FinalImagePath = finalPhotoPath;

                        this.LogInfo(
                            $"✅ Final composite saved: {Path.GetFileName(finalPhotoPath)} ({templateWidth}x{templateHeight} @ 100% quality)"
                        );

                        SaveIndividualPhotos(sessionFolder, templateWidth, templateHeight);
                        CreateVideoFromPhotos(sessionFolder, templateWidth, templateHeight);
                        SaveInternalMetadata(sessionFolder, templateWidth, templateHeight);

                        this.LogInfo($"✅ All files saved successfully to: {sessionFolder}");

                        return finalPhotoPath;
                    }
                    catch (Exception ex)
                    {
                        this.LogError("Error in save task", ex);
                        Dispatcher.Invoke(() =>
                        {
                            MessageBox.Show(
                                $"Error saving photos: {ex.Message}",
                                "Error",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error
                            );
                        });
                        return null;
                    }
                });
            }
            catch (Exception ex)
            {
                this.LogError("Error in CreateAndSaveFinalImageAsync", ex);
                MessageBox.Show(
                    $"Error saving photos: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                return null;
            }
        }

        private RenderTargetBitmap RenderFinalImage(int width, int height)
        {
            try
            {
                var drawingVisual = new DrawingVisual();
                using (var drawingContext = drawingVisual.RenderOpen())
                {
                    for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
                    {
                        var slot = PhotoSlots[i];
                        if (slot.IsFilled && slot.OriginalCameraPhoto != null)
                        {
                            double slotAspectRatio = slot.OriginalWidth / slot.OriginalHeight;
                            var croppedOriginal = CropToAspectRatio(
                                slot.OriginalCameraPhoto,
                                slotAspectRatio
                            );

                            var scaledImage = new TransformedBitmap(
                                croppedOriginal,
                                new ScaleTransform(
                                    slot.OriginalWidth / croppedOriginal.PixelWidth,
                                    slot.OriginalHeight / croppedOriginal.PixelHeight
                                )
                            );
                            scaledImage.Freeze();

                            var maskedImage = ApplyShapeMask(scaledImage, slot);

                            var rect = new System.Windows.Rect(
                                slot.OriginalX,
                                slot.OriginalY,
                                slot.OriginalWidth,
                                slot.OriginalHeight
                            );

                            if (slot.Rotation != 0)
                            {
                                double centerX = slot.OriginalX + (slot.OriginalWidth / 2);
                                double centerY = slot.OriginalY + (slot.OriginalHeight / 2);
                                drawingContext.PushTransform(
                                    new RotateTransform(slot.Rotation, centerX, centerY)
                                );
                            }

                            drawingContext.DrawImage(maskedImage, rect);

                            if (slot.Rotation != 0)
                            {
                                drawingContext.Pop();
                            }

                            this.LogInfo(
                                $"🖼️ Rendered slot {i + 1}: Camera {slot.OriginalCameraPhoto.PixelWidth}x{slot.OriginalCameraPhoto.PixelHeight} → Final {slot.OriginalWidth}x{slot.OriginalHeight}"
                            );
                        }
                    }

                    drawingContext.DrawImage(
                        _selectedFrame.TemplatePath,
                        new System.Windows.Rect(0, 0, width, height)
                    );
                }

                var renderTarget = new RenderTargetBitmap(
                    width,
                    height,
                    96,
                    96,
                    PixelFormats.Pbgra32
                );
                renderTarget.Render(drawingVisual);
                renderTarget.Freeze();

                this.LogInfo($"✅ Final composite rendered at {width}x{height} with rotations");
                return renderTarget;
            }
            catch (Exception ex)
            {
                this.LogError("Error rendering final image", ex);
                throw;
            }
        }

        private void SaveIndividualPhotos(string folderPath, int templateWidth, int templateHeight)
        {
            try
            {
                for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
                {
                    var slot = PhotoSlots[i];
                    if (slot.IsFilled && slot.OriginalCameraPhoto != null)
                    {
                        string photoPath = Path.Combine(folderPath, $"photo_{i + 1}.jpg");
                        SaveBitmapSourceAsJpg(slot.OriginalCameraPhoto, photoPath, 100);

                        this.LogInfo(
                            $"💾 Saved photo {i + 1}: {slot.OriginalCameraPhoto.PixelWidth}x{slot.OriginalCameraPhoto.PixelHeight}"
                        );

                        if (slot.MaskedContent != null)
                        {
                            string maskedPath = Path.Combine(
                                folderPath,
                                $"photo_{i + 1}_framed.png"
                            );
                            SaveBitmapSourceAsPng(slot.MaskedContent, maskedPath);
                            this.LogInfo(
                                $"   Also saved framed version: {slot.MaskedContent.PixelWidth}x{slot.MaskedContent.PixelHeight}"
                            );
                        }
                    }
                }

                this.LogInfo(
                    $"✅ Saved {PhotoSlots.Count(s => s.IsFilled)} individual photos at maximum quality"
                );
            }
            catch (Exception ex)
            {
                this.LogError("Error saving individual photos", ex);
                throw;
            }
        }

        private void CreateVideoFromPhotos(string folderPath, int templateWidth, int templateHeight)
        {
            try
            {
                string videoPath = Path.Combine(folderPath, "animation.mp4");

                var firstSlot = PhotoSlots.FirstOrDefault(s =>
                    s.IsFilled && s.OriginalCameraPhoto != null
                );
                if (firstSlot == null || firstSlot.OriginalCameraPhoto == null)
                {
                    this.LogWarning("⚠ No filled slots found for video creation");
                    return;
                }

                int videoWidth = firstSlot.OriginalCameraPhoto.PixelWidth;
                int videoHeight = firstSlot.OriginalCameraPhoto.PixelHeight;

                int fps = 30;
                int framesPerPhoto = 15;

                this.LogInfo(
                    $"📹 Creating MP4 video {videoWidth}x{videoHeight} @ {fps}fps using original uncropped camera photos"
                );

                using (
                    var videoWriter = new VideoWriter(
                        videoPath,
                        VideoWriter.FourCC('a', 'v', 'c', '1'),
                        fps,
                        new OpenCvSharp.Size(videoWidth, videoHeight)
                    )
                )
                {
                    if (!videoWriter.IsOpened())
                    {
                        this.LogWarning(
                            "Failed to open video writer with avc1 codec, trying fallback mp4v"
                        );
                        var fallbackWriter = new VideoWriter(
                            videoPath,
                            VideoWriter.FourCC('m', 'p', '4', 'v'),
                            fps,
                            new OpenCvSharp.Size(videoWidth, videoHeight)
                        );

                        if (!fallbackWriter.IsOpened())
                        {
                            this.LogWarning("All video codecs failed - skipping video creation");
                            fallbackWriter.Dispose();
                            return;
                        }

                        videoWriter.Dispose();
                        CreateVideoWithWriter(
                            fallbackWriter,
                            videoWidth,
                            videoHeight,
                            fps,
                            framesPerPhoto,
                            videoPath
                        );
                        return;
                    }

                    this.LogInfo("✅ Video writer opened with avc1/H.264 codec");
                    CreateVideoWithWriter(
                        videoWriter,
                        videoWidth,
                        videoHeight,
                        fps,
                        framesPerPhoto,
                        videoPath
                    );
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error creating video", ex);
            }
        }

        private void CreateVideoWithWriter(
            VideoWriter videoWriter,
            int videoWidth,
            int videoHeight,
            int fps,
            int framesPerPhoto,
            string videoPath
        )
        {
            Mat? bgrFrame = null;

            try
            {
                int totalFrames = 0;

                for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
                {
                    var slot = PhotoSlots[i];
                    if (slot.IsFilled && slot.OriginalCameraPhoto != null)
                    {
                        try
                        {
                            Mat frame = BitmapSourceConverter.ToMat(slot.OriginalCameraPhoto);

                            // ✅ FIX: Dispose old frame before creating new one
                            if (bgrFrame != null && !bgrFrame.IsDisposed)
                            {
                                bgrFrame.Dispose();
                                bgrFrame = null;
                            }

                            if (frame.Channels() == 4)
                            {
                                bgrFrame = new Mat();
                                Cv2.CvtColor(frame, bgrFrame, ColorConversionCodes.BGRA2BGR);
                                frame.Dispose();
                            }
                            else
                            {
                                bgrFrame = frame;
                            }

                            if (bgrFrame.Width != videoWidth || bgrFrame.Height != videoHeight)
                            {
                                Mat resizedFrame = new Mat();
                                Cv2.Resize(
                                    bgrFrame,
                                    resizedFrame,
                                    new OpenCvSharp.Size(videoWidth, videoHeight)
                                );
                                bgrFrame.Dispose();
                                bgrFrame = resizedFrame;
                            }

                            // ✅ FIX: Write frames without holding them in memory
                            for (int j = 0; j < framesPerPhoto; j++)
                            {
                                videoWriter.Write(bgrFrame);
                                totalFrames++;
                            }

                            // ✅ FIX: Dispose immediately after use
                            bgrFrame.Dispose();
                            bgrFrame = null;

                            // ✅ FIX: Force GC every 2 slots to prevent buildup
                            if ((i + 1) % 2 == 0)
                            {
                                GC.Collect(1, GCCollectionMode.Optimized, false);
                            }

                            this.LogInfo(
                                $"  ✅ Encoded slot {i + 1}/{_totalPhotos} ({framesPerPhoto} frames) from original camera"
                            );
                        }
                        catch (Exception ex)
                        {
                            this.LogWarning(
                                $"Error processing frame for slot {i + 1}: {ex.Message}"
                            );

                            // ✅ Clean up on error
                            if (bgrFrame != null && !bgrFrame.IsDisposed)
                            {
                                bgrFrame.Dispose();
                                bgrFrame = null;
                            }
                        }
                    }
                }

                videoWriter.Release();
                videoWriter.Dispose();

                // ✅ FIX: Final cleanup
                if (bgrFrame != null && !bgrFrame.IsDisposed)
                {
                    bgrFrame.Dispose();
                }

                this.LogInfo(
                    $"✅ Video created: {Path.GetFileName(videoPath)} - H.264/AVC1 {videoWidth}x{videoHeight} @ {fps}fps, {totalFrames} frames (~{totalFrames / (double)fps:F1}s)"
                );

                if (File.Exists(videoPath))
                {
                    this.LogInfo(
                        $"   File size: {new FileInfo(videoPath).Length / 1024} KB - Compatible with all devices"
                    );
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error in video writer", ex);

                // ✅ Emergency cleanup
                if (bgrFrame != null && !bgrFrame.IsDisposed)
                {
                    bgrFrame.Dispose();
                }

                throw;
            }
        }

        // private void CreateVideoWithWriter(
        //     VideoWriter videoWriter,
        //     int videoWidth,
        //     int videoHeight,
        //     int fps,
        //     int framesPerPhoto,
        //     string videoPath
        // )
        // {
        //     try
        //     {
        //         int totalFrames = 0;

        //         for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
        //         {
        //             var slot = PhotoSlots[i];
        //             if (slot.IsFilled && slot.OriginalCameraPhoto != null)
        //             {
        //                 try
        //                 {
        //                     Mat frame = BitmapSourceConverter.ToMat(slot.OriginalCameraPhoto);

        //                     Mat bgrFrame;
        //                     if (frame.Channels() == 4)
        //                     {
        //                         bgrFrame = new Mat();
        //                         Cv2.CvtColor(frame, bgrFrame, ColorConversionCodes.BGRA2BGR);
        //                         frame.Dispose();
        //                     }
        //                     else
        //                     {
        //                         bgrFrame = frame;
        //                     }

        //                     if (bgrFrame.Width != videoWidth || bgrFrame.Height != videoHeight)
        //                     {
        //                         Mat resizedFrame = new Mat();
        //                         Cv2.Resize(
        //                             bgrFrame,
        //                             resizedFrame,
        //                             new OpenCvSharp.Size(videoWidth, videoHeight)
        //                         );
        //                         bgrFrame.Dispose();
        //                         bgrFrame = resizedFrame;
        //                         this.LogWarning(
        //                             $"Resized frame {i + 1} from {bgrFrame.Width}x{bgrFrame.Height} to {videoWidth}x{videoHeight}"
        //                         );
        //                     }

        //                     for (int j = 0; j < framesPerPhoto; j++)
        //                     {
        //                         videoWriter.Write(bgrFrame);
        //                         totalFrames++;
        //                     }

        //                     bgrFrame.Dispose();
        //                     this.LogInfo(
        //                         $"  ✅ Encoded slot {i + 1}/{_totalPhotos} ({framesPerPhoto} frames) from original camera"
        //                     );
        //                 }
        //                 catch (Exception ex)
        //                 {
        //                     this.LogWarning(
        //                         $"Error processing frame for slot {i + 1}: {ex.Message}"
        //                     );
        //                 }
        //             }
        //         }

        //         videoWriter.Release();
        //         videoWriter.Dispose();

        //         this.LogInfo(
        //             $"✅ Video created: {Path.GetFileName(videoPath)} - H.264/AVC1 {videoWidth}x{videoHeight} @ {fps}fps, {totalFrames} frames (~{totalFrames / (double)fps:F1}s)"
        //         );

        //         if (File.Exists(videoPath))
        //         {
        //             this.LogInfo(
        //                 $"   File size: {new FileInfo(videoPath).Length / 1024} KB - Compatible with all devices"
        //             );
        //         }
        //     }
        //     catch (Exception ex)
        //     {
        //         this.LogError("Error in video writer", ex);
        //         throw;
        //     }
        // }

        private void SaveBitmapSourceAsPng(BitmapSource bitmapSource, string filePath)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                encoder.Save(fileStream);
            }
        }

        private void SaveBitmapSourceAsJpg(
            BitmapSource bitmapSource,
            string filePath,
            int quality = 100
        )
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = quality };
            encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                encoder.Save(fileStream);
            }
        }

        private void SaveInternalMetadata(string folderPath, int templateWidth, int templateHeight)
        {
            try
            {
                var metadata = new
                {
                    FramePath = _selectedFrame.TemplatePath?.UriSource?.LocalPath ?? "",
                    TemplateWidth = templateWidth,
                    TemplateHeight = templateHeight,
                    Slots = PhotoSlots
                        .Where(s => s.IsFilled)
                        .Select(s => new
                        {
                            X = s.OriginalX,
                            Y = s.OriginalY,
                            Width = s.OriginalWidth,
                            Height = s.OriginalHeight,
                            ShapeType = s.ShapeType,
                            Rotation = s.Rotation,
                            Index = s.SlotIndex,
                        })
                        .ToList(),
                };

                string metadataPath = Path.Combine(folderPath, ".photobooth_metadata.json");
                string json = JsonSerializer.Serialize(
                    metadata,
                    new JsonSerializerOptions { WriteIndented = true }
                );
                File.WriteAllText(metadataPath, json);

                try
                {
                    File.SetAttributes(metadataPath, FileAttributes.Hidden);
                }
                catch
                {
                    // Ignore if can't set hidden attribute
                }

                this.LogInfo(
                    $"💾 Saved internal metadata (hidden): {Path.GetFileName(metadataPath)} - {metadata.Slots.Count} slots with rotation data"
                );
            }
            catch (Exception ex)
            {
                this.LogWarning($"Failed to save internal metadata: {ex.Message}");
            }
        }
    }
}
