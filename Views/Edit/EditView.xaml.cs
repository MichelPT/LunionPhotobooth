using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using PhotoboothApp.Services;
using PhotoboothApp.Views.SendAndPrint;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PhotoboothApp.Views.Edit
{
    // Slot metadata structure
    public class SlotMetadata
    {
 public double X { get; set; }
  public double Y { get; set; }
        public double Width { get; set; }
     public double Height { get; set; }
  public double Rotation { get; set; }
  public int Index { get; set; }
}

    public class SessionMetadata
    {
        public string FramePath { get; set; } = "";
     public int TemplateWidth { get; set; }
    public int TemplateHeight { get; set; }
        public List<SlotMetadata> Slots { get; set; } = new();
    }

    public partial class EditView : Page
    {
        private readonly string _imageFilePath;
     private readonly string _sessionFolder;
     private SessionMetadata? _metadata;
        
        private BitmapSource? _frameTemplate;
   private Mat? _compositeWithFrame; // Store the original composite with frame
        private List<Mat> _originalSlotImages = new();
     private List<Mat> _filteredSlotImages = new();

        public EditView(string imageFilePath)
        {
       InitializeComponent();
    _imageFilePath = imageFilePath;
    _sessionFolder = Path.GetDirectoryName(imageFilePath) ?? "";
  
         this.Loaded += EditView_Loaded;
  this.Unloaded += EditView_Unloaded;
     }

       private void EditView_Loaded(object sender, RoutedEventArgs e)
  {
      // Always reload session data when page loads
       // This ensures filters are reset if user navigates back
       LoadSession();
       
      // Subscribe to session timer
          SessionManager.TimerTick += OnSessionTimerTick;
     OnSessionTimerTick(SessionManager.GetRemainingTime());
 }

        private void LoadSession()
        {
      try
       {
      // Clear existing data first (important for page reload)
  Console.WriteLine("🔄 Loading session...");
  
        // Dispose old images if they exist
      foreach (var mat in _originalSlotImages)
       {
    mat?.Dispose();
   }
      foreach (var mat in _filteredSlotImages)
   {
    mat?.Dispose();
 }
      _originalSlotImages.Clear();
   _filteredSlotImages.Clear();
       _compositeWithFrame?.Dispose();
          _compositeWithFrame = null;
  _metadata = null;
      _frameTemplate = null;

     // Try to load metadata and individual photos
      string metadataPath = Path.Combine(_sessionFolder, "session_metadata.json");
       
        if (File.Exists(metadataPath))
   {
      Console.WriteLine("✅ Found session metadata, loading with frame reconstruction");
LoadFromMetadata(metadataPath);
      }
    else
           {
   Console.WriteLine("⚠️ No metadata found, loading composite image only");
      LoadCompositeImage();
   }
      }
    catch (Exception ex)
    {
           MessageBox.Show($"Error loading session: {ex.Message}");
   LoadCompositeImage(); // Fallback to composite
 }
        }

 private void LoadFromMetadata(string metadataPath)
    {
      string json = File.ReadAllText(metadataPath);
     _metadata = JsonSerializer.Deserialize<SessionMetadata>(json);

   if (_metadata == null) 
  {
      LoadCompositeImage();
 return;
  }

    // Load frame template
 if (File.Exists(_metadata.FramePath))
 {
       _frameTemplate = new BitmapImage(new Uri(_metadata.FramePath, UriKind.Absolute));
  Console.WriteLine($"✅ Loaded frame template: {_metadata.FramePath}");
      }

    // Load individual slot images (support both JPG and PNG)
          var photoFiles = Directory.GetFiles(_sessionFolder, "photo_*.*")
            .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || 
        f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
    .OrderBy(f => f)
        .ToList();

Console.WriteLine($"📸 Found {photoFiles.Count} slot photos");

     foreach (var photoFile in photoFiles)
       {
var mat = Cv2.ImRead(photoFile, ImreadModes.Unchanged);
    _originalSlotImages.Add(mat);
            _filteredSlotImages.Add(mat.Clone());
     Console.WriteLine($"  ✅ Loaded: {Path.GetFileName(photoFile)}");
        }

   RenderCompositeFromSlots();
}

        private void LoadCompositeImage()
        {
      // Fallback: load the final composite image
  if (File.Exists(_imageFilePath))
 {
      var mat = Cv2.ImRead(_imageFilePath, ImreadModes.Color);
      _originalSlotImages.Add(mat);
      _filteredSlotImages.Add(mat.Clone());
    
       FinalPhotoImage.Source = mat.ToBitmapSource();
  Console.WriteLine("✅ Loaded composite image (no frame reconstruction available)");
      }
        }
     private void RenderCompositeFromSlots()
        {
   if (_metadata == null || _frameTemplate == null)
          {
        return;
      }

     int width = _metadata.TemplateWidth;
        int height = _metadata.TemplateHeight;

   var drawingVisual = new DrawingVisual();
   using (var drawingContext = drawingVisual.RenderOpen())
       {
   // Draw each filtered slot image
 for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
         {
     var slot = _metadata.Slots[i];
        var slotImage = _filteredSlotImages[i].ToBitmapSource();

       var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

            if (slot.Rotation != 0)
     {
      drawingContext.PushTransform(new RotateTransform(slot.Rotation,
    slot.X + slot.Width / 2,
         slot.Y + slot.Height / 2));
        }

    drawingContext.DrawImage(slotImage, rect);

        if (slot.Rotation != 0)
     {
       drawingContext.Pop();
  }
       }

      // Draw frame template on top
    drawingContext.DrawImage(_frameTemplate, new System.Windows.Rect(0, 0, width, height));
       }

var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
   renderTarget.Render(drawingVisual);
       renderTarget.Freeze();

    FinalPhotoImage.Source = renderTarget;
        }

  private void ApplyFilter(Func<Mat, Mat>? filterFunc)
     {
   if (_originalSlotImages.Count == 0) return;

      // Clear current filtered images
foreach (var mat in _filteredSlotImages)
       {
mat?.Dispose();
    }
  _filteredSlotImages.Clear();

  if (filterFunc == null)
   {
    // Reset: clone original images
 foreach (var original in _originalSlotImages)
     {
_filteredSlotImages.Add(original.Clone());
           }
  }
  else
{
    // Apply filter to each slot image
    foreach (var original in _originalSlotImages)
          {
      // Handle RGBA images
 if (original.Channels() == 4)
  {
  var channels = Cv2.Split(original);
     var alphaChannel = channels[3];

  // Create BGR from first 3 channels
     var bgrImage = new Mat();
    Cv2.Merge(new[] { channels[0], channels[1], channels[2] }, bgrImage);

  // Apply filter
   var filtered = filterFunc(bgrImage);

   // Add alpha back
 var filteredChannels = Cv2.Split(filtered);
var result = new Mat();
    Cv2.Merge(new[] { filteredChannels[0], filteredChannels[1], filteredChannels[2], alphaChannel }, result);

       _filteredSlotImages.Add(result);

    // Cleanup
               bgrImage.Dispose();
  filtered.Dispose();
         foreach (var ch in channels) ch.Dispose();
    foreach (var ch in filteredChannels) ch.Dispose();
     }
        else
 {
        _filteredSlotImages.Add(filterFunc(original));
  }
       }
   }

      // Re-render the composite with frame
      if (_metadata != null && _frameTemplate != null)
   {
 RenderCompositeFromSlots();
      }
 else
   {
         // No metadata - just show the filtered composite
  if (_filteredSlotImages.Count > 0)
     {
    FinalPhotoImage.Source = _filteredSlotImages[0].ToBitmapSource();
  }
    }
 }

        private void GrayscaleButton_Click(object sender, RoutedEventArgs e)
        {
ApplyFilter(img =>
 {
           var gray = img.CvtColor(ColorConversionCodes.BGR2GRAY);
      return gray.CvtColor(ColorConversionCodes.GRAY2BGR);
   });
  }

 private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
     ApplyFilter(null);
        }

        private void ColdFilterButton_Click(object sender, RoutedEventArgs e)
        {
  ApplyFilter(ApplyColdEffect);
   }

        private void WarmFilterButton_Click(object sender, RoutedEventArgs e)
 {
          ApplyFilter(ApplyWarmEffect);
        }

        private Mat ApplyColdEffect(Mat input)
    {
       Mat result = input.Clone();
        Mat[] channels = Cv2.Split(result);

       // Increase Blue
  channels[0] = channels[0] * 1.15;
       Cv2.Threshold(channels[0], channels[0], 255, 255, ThresholdTypes.Trunc);

      // Reduce Red
        channels[2] = channels[2] * 0.85;

            Cv2.Merge(channels, result);
        foreach (var ch in channels) ch.Dispose();
return result;
        }

     private Mat ApplyWarmEffect(Mat input)
    {
          Mat result = input.Clone();
     Mat[] channels = Cv2.Split(result);

 // Increase Red
      channels[2] = channels[2] * 1.15;
        Cv2.Threshold(channels[2], channels[2], 255, 255, ThresholdTypes.Trunc);

          // Increase Green
  channels[1] = channels[1] * 1.05;
      Cv2.Threshold(channels[1], channels[1], 255, 255, ThresholdTypes.Trunc);

    // Reduce Blue
        channels[0] = channels[0] * 0.85;

 Cv2.Merge(channels, result);
    foreach (var ch in channels) ch.Dispose();
  return result;
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
    {
 string finalPathToPass = _imageFilePath;

  try
    {
      if (_metadata != null && _frameTemplate != null && _filteredSlotImages.Count > 0)
      {
 // Save the filtered composite with frame
          SaveFilteredCompositeWithFrame();
  Console.WriteLine("✅ Saved filtered composite with frame");
       }
            else if (_filteredSlotImages.Count > 0)
         {
     // Save the filtered composite without frame reconstruction
        SaveFilteredCompositeSimple();
   Console.WriteLine("✅ Saved filtered composite (no frame)");
     }

     finalPathToPass = _imageFilePath;
       }
 catch (Exception ex)
    {
   MessageBox.Show($"Failed to save filter changes: {ex.Message}");
   return;
   }

         if (NavigationService != null)
     {
    NavigationService.Navigate(new SendAndPrintView(finalPathToPass));
   }
  }

    private void SaveFilteredCompositeWithFrame()
 {
if (_metadata == null || _frameTemplate == null) return;

   int width = _metadata.TemplateWidth;
int height = _metadata.TemplateHeight;

   var drawingVisual = new DrawingVisual();
  using (var drawingContext = drawingVisual.RenderOpen())
  {
   // Draw each filtered slot image
      for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
    {
 var slot = _metadata.Slots[i];
    var slotImage = _filteredSlotImages[i].ToBitmapSource();

       var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

  if (slot.Rotation != 0)
   {
   drawingContext.PushTransform(new RotateTransform(slot.Rotation,
     slot.X + slot.Width / 2,
   slot.Y + slot.Height / 2));
    }

    drawingContext.DrawImage(slotImage, rect);

   if (slot.Rotation != 0)
  {
drawingContext.Pop();
 }
     }

   // Draw frame on top
       drawingContext.DrawImage(_frameTemplate, new System.Windows.Rect(0, 0, width, height));
    }

     var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
    renderTarget.Render(drawingVisual);

      // Save as JPG with high quality
      var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
 encoder.Frames.Add(BitmapFrame.Create(renderTarget));

using (var fileStream = new FileStream(_imageFilePath, FileMode.Create))
 {
   encoder.Save(fileStream);
        }

   // ✅ IMPORTANT: Also save the filtered individual slot photos
        // This ensures when user comes back, they see the filtered versions
        SaveFilteredSlotPhotos();
        
      Console.WriteLine("✅ Saved filtered composite and individual slot photos");
}

  private void SaveFilteredSlotPhotos()
        {
     // Save each filtered slot image back to photo_*.jpg
       for (int i = 0; i < _filteredSlotImages.Count; i++)
       {
 string photoPath = Path.Combine(_sessionFolder, $"photo_{i + 1}.jpg");
      
        try
       {
       // Save as JPG with high quality
       var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
var bitmapSource = _filteredSlotImages[i].ToBitmapSource();
    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

   using (var fileStream = new FileStream(photoPath, FileMode.Create))
    {
 encoder.Save(fileStream);
 }
       
     Console.WriteLine($"  ✅ Saved filtered slot photo: {Path.GetFileName(photoPath)}");
    }
     catch (Exception ex)
{
      Console.WriteLine($"  ⚠️ Failed to save slot photo {i + 1}: {ex.Message}");
  }
  }
 }

  private void SaveFilteredCompositeSimple()
   {
   // Save the filtered composite image without frame reconstruction
    if (_filteredSlotImages.Count > 0)
  {
    // Save as JPG with high quality
 var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
   var bitmapSource = _filteredSlotImages[0].ToBitmapSource();
     encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

   using (var fileStream = new FileStream(_imageFilePath, FileMode.Create))
  {
      encoder.Save(fileStream);
     }
 }
        }

     private void EditView_Unloaded(object sender, RoutedEventArgs e)
 {
// Dispose OpenCV resources
      _compositeWithFrame?.Dispose();
   
 foreach (var mat in _originalSlotImages)
    {
  mat?.Dispose();
    }
   
    foreach (var mat in _filteredSlotImages)
  {
    mat?.Dispose();
  }

  _originalSlotImages.Clear();
    _filteredSlotImages.Clear();
       
 // Unsubscribe from session timer
    SessionManager.TimerTick -= OnSessionTimerTick;
  }

   private void OnSessionTimerTick(TimeSpan remainingTime)
{
  Dispatcher.Invoke(() =>
    {
  if (SessionTimerText != null)
 {
SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
   }
});
}
    }
}

