using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using PhotoboothApp.Services;
using PhotoboothApp.Views.Edit;
using PhotoboothApp.Views.SelectFrame;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PhotoboothApp.Views.PhotoSession
{
    // Kelas helper untuk JSON
    public class FrameLayout { public int PhotosTake { get; set; } public SlotData[] Slots { get; set; } = Array.Empty<SlotData>(); }
    public class SlotData { public double X { get; set; } public double Y { get; set; } public double Width { get; set; } public double Height { get; set; } }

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
        private BitmapSource? _content;
        public BitmapSource? Content
        {
            get => _content;
            set { _content = value; OnPropertyChanged(nameof(Content)); }
        }
        public bool IsFilled { get; set; } = false;
        public int SlotIndex { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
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
        public ObservableCollection<PhotoSlot> PhotoSlots { get; set; } = new();
        public FrameModel SelectedFrame => _selectedFrame;

        private bool _isCameraFeedActive = false;

        public PhotoSessionView(FrameModel selectedFrame)
        {
            InitializeComponent();
            _selectedFrame = selectedFrame;
            this.DataContext = this;
            this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;
            this.SizeChanged += Page_SizeChanged;
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            FramePreviewImage.InvalidateMeasure();
            LoadLayoutFromJson();
            CameraService.Instance.FrameReady += OnFrameReady;
            _isCameraFeedActive = true;
            SessionManager.TimerTick += OnSessionTimerTick;
            OnSessionTimerTick(SessionManager.GetRemainingTime());

            // Initial state
            StartButton.Visibility = Visibility.Visible;
            ActionButtonsPanel.Visibility = Visibility.Collapsed;
            MessageText.Text = "Click the \"Start\" button to take a photo.";
            MessageText.Visibility = Visibility.Visible;
        }

        private void OnFrameReady(BitmapSource frame)
        {
            _latestCameraFrame = frame;
            CameraFeedImage.Source = frame;
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            CameraService.Instance.FrameReady -= OnFrameReady;
            _isCameraFeedActive = false;
            SessionManager.TimerTick -= OnSessionTimerTick;
            _countdownTimer?.Stop();
            _latestCameraFrame = null;
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            Dispatcher.Invoke(() =>
            {
                SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
            });
        }

        private void Page_SizeChanged(object sender, SizeChangedEventArgs e) => LoadLayoutFromJson();

        private void LoadLayoutFromJson()
        {
            if (string.IsNullOrEmpty(_selectedFrame.LayoutPath) || !File.Exists(_selectedFrame.LayoutPath) || _selectedFrame.TemplatePath == null) return;
            string jsonContent = File.ReadAllText(_selectedFrame.LayoutPath);
            var layout = JsonSerializer.Deserialize<FrameLayout>(jsonContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (layout != null)
            {
                _totalPhotos = layout.PhotosTake > 0 ? layout.PhotosTake : layout.Slots.Length;

                PhotoSlots.Clear();
                double originalFrameWidth = _selectedFrame.TemplatePath.PixelWidth;
                double originalFrameHeight = _selectedFrame.TemplatePath.PixelHeight;

                Dispatcher.InvokeAsync(() => {
                    var container = FramePreviewImage.Parent as FrameworkElement;
                    if (container == null) return;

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
                            PhotoSlots.Add(new PhotoSlot
                            {
                                SlotIndex = i,
                                OriginalX = slotData.X,
                                OriginalY = slotData.Y,
                                OriginalWidth = slotData.Width,
                                OriginalHeight = slotData.Height,
                                X = (slotData.X * scale) + offsetX,
                                Y = (slotData.Y * scale) + offsetY,
                                Width = slotData.Width * scale,
                                Height = slotData.Height * scale
                            });
                        }
                    }
                }, DispatcherPriority.ContextIdle);
            }
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isWaitingForStart)
            {
                // First photo or retaking
                if (_selectedSlotForRetake != null)
                {
                    // Retaking a specific photo
                    StartCountdownForCapture();
                }
                else
                {
                    // Taking next photo in sequence
                    StartCountdownForCapture();
                }
            }
        }

        private void StartCountdownForCapture()
        {
            _isWaitingForStart = false;
            StartButton.IsEnabled = false;
            _countdownValue = 3;
            MessageText.Text = "Get ready!";
            MessageText.Visibility = Visibility.Visible;

            // Show live preview in the slot that will be filled
            PhotoSlot? targetSlot = _selectedSlotForRetake ?? PhotoSlots.FirstOrDefault(s => !s.IsFilled);
            if (targetSlot != null)
            {
                // Create a timer to update the preview slot with live camera feed
                var previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                previewTimer.Tick += (s, args) =>
                {
                    if (_latestCameraFrame != null && !targetSlot.IsFilled)
                    {
                        double slotAspectRatio = targetSlot.OriginalWidth / targetSlot.OriginalHeight;
                        var croppedPreview = CropToAspectRatio(_latestCameraFrame, slotAspectRatio);
                        targetSlot.Content = croppedPreview;
                    }
                };
                previewTimer.Start();

                Task.Delay(1000).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                        _countdownTimer.Tick += async (s, e) =>
                        {
                            if (_countdownValue > 0)
                            {
                                MessageText.Text = _countdownValue.ToString();
                                _countdownValue--;
                            }
                            else
                            {
                                _countdownTimer?.Stop();
                                previewTimer.Stop();
                                MessageText.Text = "CHEESE!";
                                CapturePhoto();
                                await Task.Delay(500);
                                CheckPhotoSessionStatus();
                            }
                        };
                        _countdownTimer.Start();
                    });
                });
            }
        }

        private void CapturePhoto()
        {
            if (_latestCameraFrame == null) return;

            PhotoSlot? slotToFill;

            if (_selectedSlotForRetake != null)
            {
                // Retaking a specific photo
                slotToFill = _selectedSlotForRetake;
                _selectedSlotForRetake = null;
            }
            else
            {
                // Taking next photo in sequence
                slotToFill = PhotoSlots.FirstOrDefault(s => !s.IsFilled);
                if (slotToFill != null)
                {
                    _photosTaken++;
                }
            }

            if (slotToFill == null) return;

            double slotAspectRatio = slotToFill.OriginalWidth / slotToFill.OriginalHeight;
            var processedImage = CropToAspectRatio(_latestCameraFrame, slotAspectRatio);

            processedImage.Freeze();
            slotToFill.Content = processedImage;
            slotToFill.IsFilled = true;
        }

        private void CheckPhotoSessionStatus()
        {
            if (_photosTaken >= _totalPhotos)
            {
                // All photos taken - re-enable camera feed for selection view
                if (!_isCameraFeedActive)
                {
                    CameraService.Instance.FrameReady += OnFrameReady;
                    _isCameraFeedActive = true;
                }

                MessageText.Text = "Select the photo you want to retake,\nthen click the \"Retake\" button to capture it again.";
                MessageText.Visibility = Visibility.Visible;
                StartButton.Visibility = Visibility.Collapsed;
                ActionButtonsPanel.Visibility = Visibility.Visible;
                _isWaitingForStart = true;
                _selectedSlotForRetake = null; // Clear any previous selection
            }
            else
            {
                // More photos to take
                MessageText.Text = "Click the \"Start\" button to take a photo.";
                MessageText.Visibility = Visibility.Visible;
                StartButton.IsEnabled = true;
                _isWaitingForStart = true;
            }
        }

        private void PhotoSlot_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Only allow selecting photos after all photos are taken
            if (_photosTaken < _totalPhotos) return;

            var button = sender as Button;
            if (button?.Tag is PhotoSlot slot && slot.IsFilled && slot.Content != null)
            {
                _selectedSlotForRetake = slot;

                // Stop showing live feed and show the selected photo (cropped to maintain aspect ratio)
                if (_isCameraFeedActive)
                {
                    CameraService.Instance.FrameReady -= OnFrameReady;
                    _isCameraFeedActive = false;
                }

                // Display the photo properly sized on main screen
                CameraFeedImage.Source = slot.Content;
                CameraFeedImage.Stretch = Stretch.Uniform;

                MessageText.Text = $"Photo {slot.SlotIndex + 1} selected.\nClick \"Retake\" to capture it again.";
                MessageText.Visibility = Visibility.Visible;
            }

            e.Handled = true;
        }

        private void RetakeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedSlotForRetake == null)
            {
                MessageText.Text = "Please select a photo from the frame first.";
                MessageText.Visibility = Visibility.Visible;
                return;
            }

            // Re-enable camera feed
            if (!_isCameraFeedActive)
            {
                CameraService.Instance.FrameReady += OnFrameReady;
                _isCameraFeedActive = true;
            }

            // Hide action buttons and show start button
            ActionButtonsPanel.Visibility = Visibility.Collapsed;
            StartButton.Visibility = Visibility.Visible;
            StartButton.IsEnabled = true;

            MessageText.Text = "Click the \"Start\" button to retake the photo.";
            MessageText.Visibility = Visibility.Visible;
            _isWaitingForStart = true;
        }

        private BitmapSource CropToAspectRatio(BitmapSource source, double targetAspectRatio)
        {
            double sourceAspectRatio = (double)source.PixelWidth / source.PixelHeight;

            int cropX = 0, cropY = 0, cropWidth = source.PixelWidth, cropHeight = source.PixelHeight;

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

            var croppedBitmap = new CroppedBitmap(source, new Int32Rect(cropX, cropY, cropWidth, cropHeight));
            return croppedBitmap;
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            ActionButtonsPanel.Visibility = Visibility.Collapsed;
            MessageText.Visibility = Visibility.Visible;
            MessageText.Text = "Processing...";
            await Task.Delay(500);

            string? finalImagePath = await CreateAndSaveFinalImageAsync();

            if (NavigationService != null && finalImagePath != null)
            {
                NavigationService.Navigate(new EditView(finalImagePath));
            }
        }

        private async Task<string?> CreateAndSaveFinalImageAsync()
        {
            if (_selectedFrame.TemplatePath == null) return null;

            int templateWidth = _selectedFrame.TemplatePath.PixelWidth;
            int templateHeight = _selectedFrame.TemplatePath.PixelHeight;

            // Create timestamped folder
            string exportDir = Path.Combine(Directory.GetCurrentDirectory(), "ExportedPhotos");
            string sessionFolder = Path.Combine(exportDir, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(sessionFolder);

            // Render final image with frame
            var finalImage = RenderFinalImage(templateWidth, templateHeight);

            return await Task.Run(() =>
            {
                try
                {
                    // 1. Save final photo with frame
                    string finalPhotoPath = Path.Combine(sessionFolder, "final_with_frame.png");
                    SaveBitmapSourceAsPng(finalImage, finalPhotoPath);

                    // 2. Save individual photos
                    SaveIndividualPhotos(sessionFolder, templateWidth, templateHeight);

                    // 3. Create and save MP4 video
                    CreateVideoFromPhotos(sessionFolder, templateWidth, templateHeight);

                    return finalPhotoPath;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error saving photos: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return null;
                }
            });
        }

        private RenderTargetBitmap RenderFinalImage(int width, int height)
        {
            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                // Draw each captured photo first
                for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
                {
                    var slot = PhotoSlots[i];
                    if (slot.IsFilled && slot.Content != null)
                    {
                        var rect = new System.Windows.Rect(slot.OriginalX, slot.OriginalY, slot.OriginalWidth, slot.OriginalHeight);
                        drawingContext.DrawImage(slot.Content, rect);
                    }
                }

                // Draw template frame on top
                drawingContext.DrawImage(_selectedFrame.TemplatePath, new System.Windows.Rect(0, 0, width, height));
            }

            var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            renderTarget.Render(drawingVisual);
            renderTarget.Freeze();
            return renderTarget;
        }

        private void SaveIndividualPhotos(string folderPath, int templateWidth, int templateHeight)
        {
            for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
            {
                var slot = PhotoSlots[i];
                if (slot.IsFilled && slot.Content != null)
                {
                    string photoPath = Path.Combine(folderPath, $"photo_{i + 1}.png");
                    SaveBitmapSourceAsPng(slot.Content, photoPath);
                }
            }
        }

        private void CreateVideoFromPhotos(string folderPath, int templateWidth, int templateHeight)
        {
            try
            {
                string videoPath = Path.Combine(folderPath, "animation.mp4");

                // Get the first photo to determine dimensions
                var firstSlot = PhotoSlots.FirstOrDefault(s => s.IsFilled && s.Content != null);
                if (firstSlot == null || firstSlot.Content == null) return;

                int videoWidth = firstSlot.Content.PixelWidth;
                int videoHeight = firstSlot.Content.PixelHeight;

                int fps = 30;
                int framesPerPhoto = 15; // 36 frames at 30fps = 1.2 seconds

                using (var videoWriter = new VideoWriter(
                    videoPath,
                    FourCC.H264,
                    fps,
                    new OpenCvSharp.Size(videoWidth, videoHeight)))
                {
                    if (!videoWriter.IsOpened())
                    {
                        System.Diagnostics.Debug.WriteLine("Failed to open video writer");
                        return;
                    }

                    for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
                    {
                        var slot = PhotoSlots[i];
                        if (slot.IsFilled && slot.Content != null)
                        {
                            Mat frame = BitmapSourceConverter.ToMat(slot.Content);

                            for (int j = 0; j < framesPerPhoto; j++)
                            {
                                videoWriter.Write(frame);
                            }

                            frame.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error creating video: {ex.Message}");
            }
        }

        private void SaveBitmapSourceAsPng(BitmapSource bitmapSource, string filePath)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                encoder.Save(fileStream);
            }
        }
    }
}