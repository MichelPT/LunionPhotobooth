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
using System.Windows.Input; // ✅ Added for TouchEventArgs
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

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
  public string ShapeType { get; set; } = "Rectangle"; // Rectangle, Circle, Ellipse, Polygon, etc.
        public double[]? Points { get; set; } // For polygons/irregular shapes: [x1,y1,x2,y2,...]
        public double Rotation { get; set; } = 0; // Rotation angle in degrees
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
     set { _content = value; OnPropertyChanged(nameof(Content)); }
        }

   private BitmapSource? _maskedContent;
        public BitmapSource? MaskedContent
 {
            get => _maskedContent;
            set { _maskedContent = value; OnPropertyChanged(nameof(MaskedContent)); }
        }

  // NEW: Store the original uncropped photo from camera
        private BitmapSource? _originalCameraPhoto;
        public BitmapSource? OriginalCameraPhoto
        {
            get => _originalCameraPhoto;
     set { _originalCameraPhoto = value; OnPropertyChanged(nameof(OriginalCameraPhoto)); }
    }

        private bool _isFilled = false;
   public bool IsFilled
        {
            get => _isFilled;
            set { _isFilled = value; OnPropertyChanged(nameof(IsFilled)); }
      }

 private bool _isSelected = false;
        public bool IsSelected
        {
       get => _isSelected;
  set { _isSelected = value; OnPropertyChanged(nameof(IsSelected)); }
        }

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
      private DispatcherTimer? _previewTimer;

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
  
      // ✅ Wait for camera if not ready yet (shouldn't happen often with parallel init)
            if (!CameraService.Instance.IsReady)
          {
      Console.WriteLine("⏳ Camera not ready yet, waiting...");
        MessageText.Text = "Initializing camera, please wait...";
      MessageText.Visibility = Visibility.Visible;
     StartButton.IsEnabled = false;
       
  // Subscribe to camera ready event with Action (not EventHandler)
             Action? cameraReadyHandler = null;
              cameraReadyHandler = () =>
 {
      Dispatcher.Invoke(() =>
              {
    Console.WriteLine("✅ Camera ready, enabling start button");
            MessageText.Text = "Click the \"Start\" button to take a photo.";
    StartButton.IsEnabled = true;
      });
   
 // Unsubscribe after handling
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
            _previewTimer?.Stop();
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

      // Scale polygon points if available
      double[] scaledPoints = Array.Empty<double>();
     if (slotData.Points != null && slotData.Points.Length > 0)
              {
          scaledPoints = new double[slotData.Points.Length];
           for (int j = 0; j < slotData.Points.Length; j += 2)
         {
       scaledPoints[j] = (slotData.Points[j] * scale) + offsetX;
        scaledPoints[j + 1] = (slotData.Points[j + 1] * scale) + offsetY;
          }
    }

       PhotoSlots.Add(new PhotoSlot
       {
          SlotIndex = i,
   ShapeType = slotData.ShapeType ?? "Rectangle",
     OriginalX = slotData.X,
 OriginalY = slotData.Y,
            OriginalWidth = slotData.Width,
             OriginalHeight = slotData.Height,
         OriginalPoints = slotData.Points ?? Array.Empty<double>(),
             Rotation = slotData.Rotation,
        X = (slotData.X * scale) + offsetX,
      Y = (slotData.Y * scale) + offsetY,
        Width = slotData.Width * scale,
             Height = slotData.Height * scale,
              ScaledPoints = scaledPoints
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
         StartCountdownForCapture();
      e.Handled = true;
       }
    }

      // ✅ Touch event handler for Start button
     private void StartButton_TouchDown(object sender, TouchEventArgs e)
   {
            if (_isWaitingForStart)
         {
                StartCountdownForCapture();
           e.Handled = true;
            }
        }

        private void StartCountdownForCapture()
    {
     _isWaitingForStart = false;
      StartButton.IsEnabled = false;
            _countdownValue = 3;
            MessageText.Text = "Get ready!";
   MessageText.Visibility = Visibility.Visible;

            PhotoSlot? targetSlot = _selectedSlotForRetake ?? PhotoSlots.FirstOrDefault(s => !s.IsFilled);
    if (targetSlot != null)
            {
     _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
       _previewTimer.Tick += (s, args) =>
   {
      // Allow preview for both new photos and retakes
     if (_latestCameraFrame != null)
         {
       var processedPreview = ProcessImageForSlot(_latestCameraFrame, targetSlot);
            targetSlot.Content = processedPreview;
      targetSlot.MaskedContent = ApplyShapeMask(processedPreview, targetSlot);
 }
         };
     _previewTimer.Start();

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
            _previewTimer?.Stop();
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
            bool isRetake = false;

    if (_selectedSlotForRetake != null)
        {
        slotToFill = _selectedSlotForRetake;
                isRetake = _selectedSlotForRetake.IsFilled; // Check if this is a retake
    _selectedSlotForRetake = null;
            }
       else
{
    slotToFill = PhotoSlots.FirstOrDefault(s => !s.IsFilled);
            }

     if (slotToFill == null) return;

  // Store the original uncropped camera frame
   var originalFrame = _latestCameraFrame.Clone();
         originalFrame.Freeze();

     var processedImage = ProcessImageForSlot(_latestCameraFrame, slotToFill);
       processedImage.Freeze();

            var maskedImage = ApplyShapeMask(processedImage, slotToFill);
            maskedImage.Freeze();

      // Store all three versions
 slotToFill.OriginalCameraPhoto = originalFrame; // NEW: Uncropped original
          slotToFill.Content = processedImage; // Cropped for display
  slotToFill.MaskedContent = maskedImage; // Cropped + masked for composite

     // Only increment photosTaken if this is a NEW photo (not a retake)
      if (!isRetake && !slotToFill.IsFilled)
     {
                _photosTaken++;
        }

            slotToFill.IsFilled = true;
   
       Console.WriteLine($"📸 Photo captured for slot {slotToFill.SlotIndex + 1}:");
          Console.WriteLine($"   Original size: {originalFrame.PixelWidth}x{originalFrame.PixelHeight}");
    Console.WriteLine($"   Cropped size: {processedImage.PixelWidth}x{processedImage.PixelHeight}");
      }

    private BitmapSource ProcessImageForSlot(BitmapSource source, PhotoSlot slot)
   {
            double slotAspectRatio = slot.OriginalWidth / slot.OriginalHeight;
            return CropToAspectRatio(source, slotAspectRatio);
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

        private BitmapSource ApplyShapeMask(BitmapSource source, PhotoSlot slot)
        {
    try
    {
        Mat srcMat = BitmapSourceConverter.ToMat(source);
          Mat mask = Mat.Zeros(srcMat.Rows, srcMat.Cols, MatType.CV_8UC1);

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

      Mat result = new Mat();
                srcMat.CopyTo(result, mask);

      // Add alpha channel for transparency
Mat[] channels = result.Split();
     Mat[] rgbaChannels;

        if (channels.Length == 3)
    {
           rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
               Cv2.Merge(rgbaChannels, result);
    }

           BitmapSource resultBitmap = BitmapSourceConverter.ToBitmapSource(result);

            srcMat.Dispose();
          mask.Dispose();
       result.Dispose();
      foreach (var ch in channels) ch.Dispose();

     return resultBitmap;
  }
            catch (Exception ex)
            {
  System.Diagnostics.Debug.WriteLine($"Error applying mask: {ex.Message}");
                return source;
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

            Cv2.Ellipse(mask, new OpenCvSharp.Point(centerX, centerY),
         new OpenCvSharp.Size(radiusX, radiusY),
    slot.Rotation, 0, 360, Scalar.White, -1);
        }

        private void ApplyRectangleMask(Mat mask, PhotoSlot slot)
        {
  Cv2.Rectangle(mask, new OpenCvSharp.Rect(0, 0, mask.Width, mask.Height), Scalar.White, -1);
        }

        private void ApplyPolygonMask(Mat mask, PhotoSlot slot)
      {
            if (slot.OriginalPoints == null || slot.OriginalPoints.Length < 6) // At least 3 points (x,y pairs)
            {
   // Fallback to rectangle
     ApplyRectangleMask(mask, slot);
                return;
       }

      // Convert points to mask coordinate space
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
          Console.WriteLine($"\n=== CheckPhotoSessionStatus ===");
            Console.WriteLine($"Photos taken: {_photosTaken} / {_totalPhotos}");
            Console.WriteLine($"Filled slots: {PhotoSlots.Count(s => s.IsFilled)}");

            if (_photosTaken >= _totalPhotos)
     {
          Console.WriteLine("✓ All photos taken - enabling retake mode");

       if (!_isCameraFeedActive)
  {
        CameraService.Instance.FrameReady += OnFrameReady;
      _isCameraFeedActive = true;
     }

  // Clear any selection
   foreach (var slot in PhotoSlots)
    {
           slot.IsSelected = false;
         }

  MessageText.Text = "Select the photo you want to retake,\nthen click the \"Retake\" button to capture it again.";
            MessageText.Visibility = Visibility.Visible;
   StartButton.Visibility = Visibility.Collapsed;
                ActionButtonsPanel.Visibility = Visibility.Visible;
            _isWaitingForStart = true;
    _selectedSlotForRetake = null;
    }
            else
    {
      Console.WriteLine($"✓ Need {_totalPhotos - _photosTaken} more photos");

           MessageText.Text = "Click the \"Start\" button to take a photo.";
              MessageText.Visibility = Visibility.Visible;
       StartButton.IsEnabled = true;
                _isWaitingForStart = true;
    }
        }

 private void PhotoSlot_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
{
            // Log ALL mouse button events for debugging
    Console.WriteLine($"\n🖱️ MOUSE EVENT DETECTED: {e.ChangedButton} button pressed");
      
// Only respond to left mouse button clicks
    if (e.ChangedButton != System.Windows.Input.MouseButton.Left)
          {
      Console.WriteLine($"⚠ Ignoring non-left mouse button: {e.ChangedButton}");
    return;
          }

 Console.WriteLine($"\n╔══════════════════════════════════════╗");
 Console.WriteLine($"║  PhotoSlot_MouseDown TRIGGERED       ║");
       Console.WriteLine($"╚══════════════════════════════════════╝");
   Console.WriteLine($"Photos taken: {_photosTaken} / {_totalPhotos}");
       Console.WriteLine($"Filled slots: {PhotoSlots.Count(s => s.IsFilled)}");
      Console.WriteLine($"Total slots: {PhotoSlots.Count}");
  
            // Only allow selecting photos after all photos are taken
            if (_photosTaken < _totalPhotos)
         {
                Console.WriteLine($"⚠ WARNING: Not all photos taken yet ({_photosTaken}/{_totalPhotos})");
        Console.WriteLine($" Slots are NOT clickable until all photos are complete.");
    return;
        }

        Console.WriteLine($"✓ All photos completed - slots are clickable");
   
  var button = sender as Button;
       if (button == null)
         {
    Console.WriteLine($"✗ ERROR: Sender is not a Button!");
  Console.WriteLine($"   Sender type: {sender?.GetType().Name ?? "null"}");
   return;
       }
   
 Console.WriteLine($"✓ Button found successfully");
            Console.WriteLine($"  - Button.Tag type: {button.Tag?.GetType().Name ?? "null"}");
       
     if (button?.Tag is PhotoSlot slot)
   {
       Console.WriteLine($"\n📸 SLOT INFORMATION:");
  Console.WriteLine($"- Slot Index: {slot.SlotIndex + 1}");
       Console.WriteLine($"  - IsFilled: {slot.IsFilled}");
    Console.WriteLine($"- Has Content: {slot.Content != null}");
   Console.WriteLine($"  - Has MaskedContent: {slot.MaskedContent != null}");
        Console.WriteLine($"  - IsSelected: {slot.IsSelected}");
      Console.WriteLine($"  - Position: ({slot.OriginalX}, {slot.OriginalY})");
          Console.WriteLine($"  - Size: {slot.OriginalWidth} x {slot.OriginalHeight}");
    
                if (slot.IsFilled && slot.Content != null)
 {
    Console.WriteLine($"\n✓ Slot {slot.SlotIndex + 1} is valid for selection");
      
         // Deselect all other slots
            int deselectedCount = 0;
       foreach (var s in PhotoSlots)
    {
        if (s.IsSelected)
  {
          s.IsSelected = false;
 deselectedCount++;
           }
           }
     if (deselectedCount > 0)
            {
   Console.WriteLine($"  - Deselected {deselectedCount} other slot(s)");
         }

          // Select this slot
      slot.IsSelected = true;
          _selectedSlotForRetake = slot;
         Console.WriteLine($"  - Selected slot {slot.SlotIndex + 1} for retake");

          // Stop showing live feed and show the selected photo
           if (_isCameraFeedActive)
             {
       CameraService.Instance.FrameReady -= OnFrameReady;
       _isCameraFeedActive = false;
 Console.WriteLine($"  - Stopped camera feed");
       }

         // Display the photo properly sized on main screen
           CameraFeedImage.Source = slot.Content;
     CameraFeedImage.Stretch = Stretch.Uniform;
         Console.WriteLine($"  - Updated camera feed with slot image");

  MessageText.Text = $"Photo {slot.SlotIndex + 1} selected.\nClick \"Retake\" to capture it again.";
             MessageText.Visibility = Visibility.Visible;
         Console.WriteLine($"  - Updated message text");
 
           Console.WriteLine($"\n✅ SLOT SELECTION COMPLETE!");
      }
     else
        {
   Console.WriteLine($"\n✗ ERROR: Slot {slot.SlotIndex + 1} is NOT valid for selection");
  if (!slot.IsFilled)
          {
    Console.WriteLine($"   Reason: Slot is not filled");
       }
             if (slot.Content == null)
  {
      Console.WriteLine($"   Reason: Slot has no content");
         }
        }
            }
  else
            {
    Console.WriteLine($"\n✗ ERROR: Button.Tag is not a PhotoSlot!");
        Console.WriteLine($"   Tag type: {button.Tag?.GetType().Name ?? "null"}");
  Console.WriteLine($"   Tag value: {button.Tag}");
     }

         e.Handled = true;
            Console.WriteLine($"═══════════════════════════════════════\n");
   }

   // ✅ Touch event handler for photo slots
        private void PhotoSlot_TouchDown(object sender, System.Windows.Input.TouchEventArgs e)
        {
            Console.WriteLine($"\n👆 TOUCH EVENT DETECTED on photo slot");
  
    // Only allow selecting photos after all photos are taken
    if (_photosTaken < _totalPhotos)
    {
                Console.WriteLine($"⚠ WARNING: Not all photos taken yet ({_photosTaken}/{_totalPhotos})");
   e.Handled = true;
      return;
     }

        var button = sender as Button;
   if (button?.Tag is PhotoSlot slot)
     {
  Console.WriteLine($"📸 Touch selected slot {slot.SlotIndex + 1}");
      
 if (slot.IsFilled && slot.Content != null)
        {
        // Deselect all other slots
           foreach (var s in PhotoSlots)
     {
              s.IsSelected = false;
      }

            // Select this slot
            slot.IsSelected = true;
        _selectedSlotForRetake = slot;

        // Stop showing live feed and show the selected photo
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
   
Console.WriteLine($"✅ Touch selection complete!");
         }
            }

   e.Handled = true;
        }

        // DEBUG: Test button to verify event system is working
        private void DebugTestButton_Click(object sender, RoutedEventArgs e)
  {
       Console.WriteLine($"\n╔══════════════════════════════════════╗");
  Console.WriteLine($"║  DEBUG TEST BUTTON CLICKED!          ║");
        Console.WriteLine($"╚══════════════════════════════════════╝");
     Console.WriteLine($"Photos taken: {_photosTaken} / {_totalPhotos}");
    Console.WriteLine($"Total slots: {PhotoSlots.Count}");
            Console.WriteLine($"Filled slots: {PhotoSlots.Count(s => s.IsFilled)}");
 
            Console.WriteLine($"\nSlot Details:");
       for (int i = 0; i < PhotoSlots.Count; i++)
   {
                var slot = PhotoSlots[i];
           Console.WriteLine($"  Slot {i + 1}:");
             Console.WriteLine($"    - IsFilled: {slot.IsFilled}");
    Console.WriteLine($"    - Has Content: {slot.Content != null}");
         Console.WriteLine($"    - Position: ({slot.OriginalX}, {slot.OriginalY})");
      Console.WriteLine($"    - Size: {slot.OriginalWidth} x {slot.OriginalHeight}");
      }
   
    // Try to manually select first filled slot
     var firstFilledSlot = PhotoSlots.FirstOrDefault(s => s.IsFilled);
          if (firstFilledSlot != null)
 {
        Console.WriteLine($"\n🎯 Attempting to manually select slot {firstFilledSlot.SlotIndex + 1}...");
   
        foreach (var s in PhotoSlots) s.IsSelected = false;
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
       
        Console.WriteLine($"✅ Manual selection successful!");
  }
            else
   {
         Console.WriteLine($"⚠ No filled slots found to select");
  }
   
            Console.WriteLine($"═══════════════════════════════════════\n");
        }

        private void RetakeButton_Click(object sender, RoutedEventArgs e)
        {
            Console.WriteLine($"\n=== RetakeButton_Click ===");
      Console.WriteLine($"Selected slot for retake: {(_selectedSlotForRetake != null ? $"Slot {_selectedSlotForRetake.SlotIndex + 1}" : "None")}");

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

    // ✅ Touch event handler for Retake button
        private void RetakeButton_TouchDown(object sender, TouchEventArgs e)
        {
            RetakeButton_Click(sender, e);
      e.Handled = true;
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

        // ✅ Touch event handler for Next button
        private void NextButton_TouchDown(object sender, TouchEventArgs e)
        {
     NextButton_Click(sender, e);
            e.Handled = true;
        }

   private async Task<string?> CreateAndSaveFinalImageAsync()
    {
    if (_selectedFrame.TemplatePath == null) return null;

      int templateWidth = _selectedFrame.TemplatePath.PixelWidth;
   int templateHeight = _selectedFrame.TemplatePath.PixelHeight;

   string exportDir = Path.Combine(Directory.GetCurrentDirectory(), "ExportedPhotos");
    string sessionFolder = Path.Combine(exportDir, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
   Directory.CreateDirectory(sessionFolder);

            // ✅ Store session folder path in SessionManager
        SessionManager.SessionFolderPath = sessionFolder;

   Console.WriteLine($"\n🎨 Creating final composite at template resolution: {templateWidth}x{templateHeight}");
         var finalImage = RenderFinalImage(templateWidth, templateHeight);

    return await Task.Run(() =>
            {
            try
    {
         string finalPhotoPath = Path.Combine(sessionFolder, "final_with_frame.jpg");
   SaveBitmapSourceAsJpg(finalImage, finalPhotoPath, 100); // ✅ Maximum quality (100)

    // ✅ Store final image path in SessionManager
       SessionManager.FinalImagePath = finalPhotoPath;

     Console.WriteLine($"✅ Final composite saved: {finalPhotoPath}");
  Console.WriteLine($"   Resolution: {templateWidth}x{templateHeight}");
    Console.WriteLine($"   Quality: 100% (no compression loss)");

        SaveIndividualPhotos(sessionFolder, templateWidth, templateHeight);
CreateVideoFromPhotos(sessionFolder, templateWidth, templateHeight);

      // Save internal metadata (hidden file, needed for filter system)
       SaveInternalMetadata(sessionFolder, templateWidth, templateHeight);

     Console.WriteLine($"\n✅ All files saved successfully to: {sessionFolder}");
  Console.WriteLine($"📊 Quality Summary:");
         Console.WriteLine($"   - Final composite: {templateWidth}x{templateHeight} @ 100% quality");
       Console.WriteLine($"   - Individual photos: Full camera resolution @ 100% quality");
  Console.WriteLine($"   - Video: Original camera aspect ratio (no stretching)");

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
   // Draw each captured photo with shape masking
   for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
   {
 var slot = PhotoSlots[i];
     if (slot.IsFilled && slot.OriginalCameraPhoto != null)
           {
     // ✅ IMPORTANT: Process the ORIGINAL camera photo at full resolution
           // This preserves maximum quality in the final composite
     
 // Crop the original camera photo to slot aspect ratio (maintains resolution)
    double slotAspectRatio = slot.OriginalWidth / slot.OriginalHeight;
           var croppedOriginal = CropToAspectRatio(slot.OriginalCameraPhoto, slotAspectRatio);
     
        // ✅ Scale the cropped image to match template dimensions
          // This ensures the photo fits perfectly in the slot at template size
         var scaledImage = new TransformedBitmap(croppedOriginal, 
  new ScaleTransform(
             slot.OriginalWidth / croppedOriginal.PixelWidth,
             slot.OriginalHeight / croppedOriginal.PixelHeight));
      scaledImage.Freeze();
    
    // Apply shape mask to the scaled image
         var maskedImage = ApplyShapeMask(scaledImage, slot);
          
        var rect = new System.Windows.Rect(slot.OriginalX, slot.OriginalY, slot.OriginalWidth, slot.OriginalHeight);

       if (slot.Rotation != 0)
     {
   drawingContext.PushTransform(new RotateTransform(slot.Rotation,
      slot.OriginalX + slot.OriginalWidth / 2,
 slot.OriginalY + slot.OriginalHeight / 2));
        }

drawingContext.DrawImage(maskedImage, rect);

    if (slot.Rotation != 0)
 {
               drawingContext.Pop();
     }
  
       Console.WriteLine($"🖼️ Rendered slot {i + 1} at template resolution:");
     Console.WriteLine($"   Original camera: {slot.OriginalCameraPhoto.PixelWidth}x{slot.OriginalCameraPhoto.PixelHeight}");
           Console.WriteLine($"   Cropped: {croppedOriginal.PixelWidth}x{croppedOriginal.PixelHeight}");
     Console.WriteLine($"   Final in template: {slot.OriginalWidth}x{slot.OriginalHeight}");
      }
       }

 // Draw template frame on top
    drawingContext.DrawImage(_selectedFrame.TemplatePath, new System.Windows.Rect(0, 0, width, height));
  }

   var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
 renderTarget.Render(drawingVisual);
         renderTarget.Freeze();
   
            Console.WriteLine($"✅ Final composite rendered at: {width}x{height}");
            return renderTarget;
   }

        private void SaveIndividualPhotos(string folderPath, int templateWidth, int templateHeight)
    {
  for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
     {
         var slot = PhotoSlots[i];
    if (slot.IsFilled && slot.OriginalCameraPhoto != null)
        {
      // ✅ Save the ORIGINAL UNCROPPED photo from camera (full resolution)
     string photoPath = Path.Combine(folderPath, $"photo_{i + 1}.jpg");
    SaveBitmapSourceAsJpg(slot.OriginalCameraPhoto, photoPath, 100); // ✅ Maximum quality (100)
      
 Console.WriteLine($"💾 Saved original photo {i + 1}: {slot.OriginalCameraPhoto.PixelWidth}x{slot.OriginalCameraPhoto.PixelHeight}");
       
    // ✅ OPTIONAL: Also save the cropped & masked version that appears in the frame
     // This is useful for previewing what appears in the final composite
   if (slot.MaskedContent != null)
          {
   string maskedPath = Path.Combine(folderPath, $"photo_{i + 1}_framed.png");
  SaveBitmapSourceAsPng(slot.MaskedContent, maskedPath);
       Console.WriteLine($"   💾 Also saved framed version: {slot.MaskedContent.PixelWidth}x{slot.MaskedContent.PixelHeight}");
   }
      }
          }
   
     Console.WriteLine($"✅ Saved {PhotoSlots.Count(s => s.IsFilled)} individual photos at maximum quality");
   }

        private void CreateVideoFromPhotos(string folderPath, int templateWidth, int templateHeight)
        {
     try
            {
    string videoPath = Path.Combine(folderPath, "animation.mp4");

          // Get the first photo to determine dimensions from ORIGINAL camera photo
  var firstSlot = PhotoSlots.FirstOrDefault(s => s.IsFilled && s.OriginalCameraPhoto != null);
         if (firstSlot == null || firstSlot.OriginalCameraPhoto == null)
        {
    Console.WriteLine("⚠ No filled slots found for video creation");
    return;
     }

      // Use original camera dimensions for video
      int videoWidth = firstSlot.OriginalCameraPhoto.PixelWidth;
       int videoHeight = firstSlot.OriginalCameraPhoto.PixelHeight;

         int fps = 30;
             int framesPerPhoto = 15; // 15 frames at 30fps = 0.5 seconds per photo

      Console.WriteLine($"📹 Creating MP4 video with FFmpeg backend...");
         Console.WriteLine($"   Video size: {videoWidth}x{videoHeight} | FPS: {fps}");
     Console.WriteLine($"   Using ORIGINAL uncropped camera photos");
   
          // Use AVC1 codec for H.264 encoding
  using (var videoWriter = new VideoWriter(
   videoPath,
 VideoWriter.FourCC('a', 'v', 'c', '1'), // H.264
     fps,
 new OpenCvSharp.Size(videoWidth, videoHeight)))
        {
    if (!videoWriter.IsOpened())
         {
     Console.WriteLine("❌ Failed to open video writer with avc1 codec");
   // Try fallback to mp4v
          Console.WriteLine("🔄 Trying fallback codec mp4v...");
         var fallbackWriter = new VideoWriter(
               videoPath,
    VideoWriter.FourCC('m', 'p', '4', 'v'),
          fps,
  new OpenCvSharp.Size(videoWidth, videoHeight));
 
             if (!fallbackWriter.IsOpened())
  {
Console.WriteLine("❌ All codecs failed - skipping video creation");
          fallbackWriter.Dispose();
      return;
           }
      
          videoWriter.Dispose();
    // Use fallback writer instead
           CreateVideoWithWriter(fallbackWriter, videoWidth, videoHeight, fps, framesPerPhoto, videoPath);
  return;
       }

       Console.WriteLine("✅ Video writer opened with avc1/H.264 codec");
         CreateVideoWithWriter(videoWriter, videoWidth, videoHeight, fps, framesPerPhoto, videoPath);
 }
        }
            catch (Exception ex)
            {
    Console.WriteLine($"❌ Error creating video: {ex.Message}");
 // Don't crash the application - video creation is optional
       }
    }

        private void CreateVideoWithWriter(VideoWriter videoWriter, int videoWidth, int videoHeight, int fps, int framesPerPhoto, string videoPath)
        {
          try
   {
 int totalFrames = 0;

       for (int i = 0; i < PhotoSlots.Count && i < _totalPhotos; i++)
    {
          var slot = PhotoSlots[i];
          // Use ORIGINAL uncropped camera photo for video
                if (slot.IsFilled && slot.OriginalCameraPhoto != null)
   {
     try
  {
    // Convert original camera photo to Mat
          Mat frame = BitmapSourceConverter.ToMat(slot.OriginalCameraPhoto);
   
            // Convert RGBA to BGR (remove alpha channel if present)
        Mat bgrFrame;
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

      // Resize to exact dimensions if needed (should match already)
  if (bgrFrame.Width != videoWidth || bgrFrame.Height != videoHeight)
        {
               Mat resizedFrame = new Mat();
          Cv2.Resize(bgrFrame, resizedFrame, new OpenCvSharp.Size(videoWidth, videoHeight));
         bgrFrame.Dispose();
          bgrFrame = resizedFrame;
  Console.WriteLine($"⚠️ Resized frame {i + 1} from {bgrFrame.Width}x{bgrFrame.Height} to {videoWidth}x{videoHeight}");
      }

    // Write this frame multiple times for duration
                  for (int j = 0; j < framesPerPhoto; j++)
     {
  videoWriter.Write(bgrFrame);
             totalFrames++;
     }

  bgrFrame.Dispose();
         Console.WriteLine($"  ✅ Encoded slot {i + 1}/{_totalPhotos} ({framesPerPhoto} frames) - Original camera size");
 }
         catch (Exception ex)
      {
         Console.WriteLine($"⚠️ Error processing frame for slot {i + 1}: {ex.Message}");
   }
 }
      }

    videoWriter.Release();
     videoWriter.Dispose();
 
           Console.WriteLine($"✅ Video created successfully: {videoPath}");
           Console.WriteLine($"   Codec: H.264/AVC1 | Size: {videoWidth}x{videoHeight} | FPS: {fps}");
       Console.WriteLine($"   Total frames: {totalFrames} | Duration: ~{totalFrames / (double)fps:F1} seconds");
                Console.WriteLine($"   ✅ No stretching - using original camera aspect ratio!");
   
                if (File.Exists(videoPath))
                {
  Console.WriteLine($"   File size: {new FileInfo(videoPath).Length / 1024} KB");
           Console.WriteLine($"   ✅ Compatible: All devices (Windows, Mac, iOS, Android, Web)");
  }
 }
    catch (Exception ex)
            {
    Console.WriteLine($"❌ Error in video writer: {ex.Message}");
         throw;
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

        private void SaveBitmapSourceAsJpg(BitmapSource bitmapSource, string filePath, int quality = 95)
      {
            // Quality: 1-100, where 100 is best quality (larger file)
       var encoder = new JpegBitmapEncoder
            {
              QualityLevel = quality
            };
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
 Slots = PhotoSlots.Where(s => s.IsFilled).Select(s => new
                    {
         X = s.OriginalX,
              Y = s.OriginalY,
Width = s.OriginalWidth,
    Height = s.OriginalHeight,
    ShapeType = s.ShapeType,
        Rotation = s.Rotation,
     Index = s.SlotIndex
   }).ToList()
       };

       // Save to hidden file (starts with dot, hidden from users in file listings)
            string metadataPath = Path.Combine(folderPath, ".photobooth_metadata.json");
                string json = JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true });
     File.WriteAllText(metadataPath, json);
    
          // Set file as hidden
                try
        {
            File.SetAttributes(metadataPath, FileAttributes.Hidden);
     }
      catch
    {
                // Ignore if can't set hidden attribute (not critical)
  }

       Console.WriteLine($"💾 Saved internal metadata (hidden): {Path.GetFileName(metadataPath)}");
           Console.WriteLine($"   Frame: {metadata.FramePath}");
       Console.WriteLine($"   Template size: {templateWidth}x{templateHeight}");
    Console.WriteLine($"   Slots: {metadata.Slots.Count}");
            }
            catch (Exception ex)
   {
            Console.WriteLine($"⚠️ Failed to save internal metadata: {ex.Message}");
                // Non-critical - filters won't work but app continues
            }
        }
    }
}
