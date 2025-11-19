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
using System.Windows.Input; // ✅ Added for TouchEventArgs
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PhotoboothApp.Views.Edit
{
        // Slot metadata structure matching PhotoSession
    public class SlotMetadata
    {
  public double X { get; set; }
        public double Y { get; set; }
public double Width { get; set; }
  public double Height { get; set; }
       public string ShapeType { get; set; } = "Rectangle";
public double Rotation { get; set; }
      public int Index { get; set; }
}

   public class SessionMetadata {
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
        // Always reload ORIGINAL photos when page loads
    // This ensures filters are reset if user navigates back from payment
   LoadSession();
     
  // Subscribe to session timer
          SessionManager.TimerTick += OnSessionTimerTick;
            OnSessionTimerTick(SessionManager.GetRemainingTime());
        }

private void LoadSession()
        {
  try
      {
   // Clear existing data first
     Console.WriteLine("🔄 Loading session - resetting to original photos...");
     Console.WriteLine($"   Session folder: {_sessionFolder}");
     Console.WriteLine($"   Image file: {Path.GetFileName(_imageFilePath)}");
     
   // Dispose old images
    foreach (var mat in _originalSlotImages) mat?.Dispose();
  foreach (var mat in _filteredSlotImages) mat?.Dispose();
     _originalSlotImages.Clear();
 _filteredSlotImages.Clear();
 _metadata = null;
_frameTemplate = null;

 // Try to load metadata (try hidden file first, then regular)
    string metadataPath = Path.Combine(_sessionFolder, ".photobooth_metadata.json");
    if (!File.Exists(metadataPath))
 {
 metadataPath = Path.Combine(_sessionFolder, "session_metadata.json");
         }
      
 if (File.Exists(metadataPath))
   {
    Console.WriteLine($"✅ Found metadata: {Path.GetFileName(metadataPath)}");
  LoadFromMetadata(metadataPath);
        }
  else
       {
     Console.WriteLine($"❌ ERROR: No metadata found in {_sessionFolder}");
          Console.WriteLine("   Looking for: .photobooth_metadata.json or session_metadata.json");
            Console.WriteLine("   ⚠️ Filter system will NOT work without metadata!");
 LoadCompositeOnly();
   }
  }
   catch (Exception ex)
{
      Console.WriteLine($"❌ Error loading session: {ex.Message}");
    Console.WriteLine($"   Stack trace: {ex.StackTrace}");
      MessageBox.Show($"Error loading session: {ex.Message}");
  LoadCompositeOnly();
}
  }

        private void LoadFromMetadata(string metadataPath)
        {
 string json = File.ReadAllText(metadataPath);
   _metadata = JsonSerializer.Deserialize<SessionMetadata>(json);

      if (_metadata == null)
      {
       Console.WriteLine("❌ Failed to deserialize metadata");
          LoadCompositeOnly();
      return;
      }

    Console.WriteLine($"✅ Metadata loaded:");
   Console.WriteLine($"   Frame path: {_metadata.FramePath}");
        Console.WriteLine($"   Template size: {_metadata.TemplateWidth}x{_metadata.TemplateHeight}");
        Console.WriteLine($"   Slots count: {_metadata.Slots.Count}");

       // Load frame template
    if (File.Exists(_metadata.FramePath))
   {
      _frameTemplate = new BitmapImage(new Uri(_metadata.FramePath, UriKind.Absolute));
  Console.WriteLine($"✅ Loaded frame template: {Path.GetFileName(_metadata.FramePath)}");
  Console.WriteLine($"   Frame size: {_frameTemplate.PixelWidth}x{_frameTemplate.PixelHeight}");
}
    else
    {
        Console.WriteLine($"❌ Frame template not found: {_metadata.FramePath}");
    }

// Load ORIGINAL individual slot photos (photo_*.jpg)
// These are the uncropped originals that filters will be applied to
    var photoFiles = Directory.GetFiles(_sessionFolder, "photo_*.jpg")
      .Where(f => !f.Contains("_original") && !f.Contains("_filtered")) // Skip backups
  .OrderBy(f => f)
       .ToList();

    Console.WriteLine($"📸 Found {photoFiles.Count} slot photos");

foreach (var photoFile in photoFiles)
    {
     var mat = Cv2.ImRead(photoFile, ImreadModes.Color);
  if (mat.Empty())
    {
       Console.WriteLine($"  ❌ Failed to load: {Path.GetFileName(photoFile)}");
     continue;
      }
     _originalSlotImages.Add(mat);
     _filteredSlotImages.Add(mat.Clone());
    Console.WriteLine($"  ✅ Loaded: {Path.GetFileName(photoFile)} ({mat.Width}x{mat.Height})");
          }

    Console.WriteLine($"Total loaded: {_originalSlotImages.Count} images");

     // Render composite with frame
 RenderCompositeFromSlots();
        }

        private void LoadCompositeOnly()
        {
    // Fallback: just show the final composite
    if (File.Exists(_imageFilePath))
    {
      var mat = Cv2.ImRead(_imageFilePath, ImreadModes.Color);
     _originalSlotImages.Add(mat);
        _filteredSlotImages.Add(mat.Clone());
       
  FinalPhotoImage.Source = mat.ToBitmapSource();
            Console.WriteLine("✅ Loaded composite image (no filter support)");
            }
        }

        private void RenderCompositeFromSlots()
{
   if (_metadata == null || _frameTemplate == null)
{
    Console.WriteLine("❌ Cannot render composite:");
        if (_metadata == null) Console.WriteLine("   - Metadata is NULL");
     if (_frameTemplate == null) Console.WriteLine("   - Frame template is NULL");
 return;
 }

     if (_filteredSlotImages.Count == 0)
      {
     Console.WriteLine("❌ Cannot render composite: No filtered images");
       return;
        }

    Console.WriteLine($"🎨 Rendering composite:");
      Console.WriteLine($"   Template size: {_metadata.TemplateWidth}x{_metadata.TemplateHeight}");
        Console.WriteLine($"   Filtered images: {_filteredSlotImages.Count}");
     Console.WriteLine($"   Metadata slots: {_metadata.Slots.Count}");

         int width = _metadata.TemplateWidth;
int height = _metadata.TemplateHeight;

 var drawingVisual = new DrawingVisual();
    using (var drawingContext = drawingVisual.RenderOpen())
     {
        // Draw each FILTERED slot image
  for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
        {
        var slot = _metadata.Slots[i];
       Console.WriteLine($"   Rendering slot {i + 1}: pos=({slot.X}, {slot.Y}) size={slot.Width}x{slot.Height}");
       
         // Process FILTERED image for slot (crop to aspect ratio + apply shape mask)
 var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
    var maskedImage = ApplyShapeMask(processedImage, slot);
 var bitmapSource = maskedImage.ToBitmapSource();

       var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

        if (slot.Rotation != 0)
      {
   drawingContext.PushTransform(new RotateTransform(slot.Rotation,
    slot.X + slot.Width / 2,
slot.Y + slot.Height / 2));
 }

    drawingContext.DrawImage(bitmapSource, rect);

        if (slot.Rotation != 0)
    {
 drawingContext.Pop();
     }

  processedImage.Dispose();
          maskedImage.Dispose();
   }

 // Draw frame template on top (frame is NOT filtered)
        Console.WriteLine($"   Drawing frame template on top");
   drawingContext.DrawImage(_frameTemplate, new System.Windows.Rect(0, 0, width, height));
     }

        var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
    renderTarget.Render(drawingVisual);
     renderTarget.Freeze();

          FinalPhotoImage.Source = renderTarget;
   Console.WriteLine($"✅ Composite rendered and displayed! UI should update now.");
        }

        private Mat ProcessImageForSlot(Mat source, SlotMetadata slot)
        {
            // Crop to slot aspect ratio
            double slotAspectRatio = slot.Width / slot.Height;
        return CropToAspectRatio(source, slotAspectRatio);
        }

        private Mat CropToAspectRatio(Mat source, double targetAspectRatio)
        {
        double sourceAspectRatio = (double)source.Width / source.Height;

 int cropX = 0, cropY = 0, cropWidth = source.Width, cropHeight = source.Height;

      if (sourceAspectRatio > targetAspectRatio)
   {
    cropWidth = (int)(source.Height * targetAspectRatio);
       cropX = (source.Width - cropWidth) / 2;
            }
            else if (sourceAspectRatio < targetAspectRatio)
          {
   cropHeight = (int)(source.Width / targetAspectRatio);
         cropY = (source.Height - cropHeight) / 2;
    }

            cropX = Math.Max(0, Math.Min(cropX, source.Width - 1));
    cropY = Math.Max(0, Math.Min(cropY, source.Height - 1));
          cropWidth = Math.Min(cropWidth, source.Width - cropX);
        cropHeight = Math.Min(cropHeight, source.Height - cropY);

   var roi = new OpenCvSharp.Rect(cropX, cropY, cropWidth, cropHeight);
     return new Mat(source, roi).Clone();
        }

        private Mat ApplyShapeMask(Mat source, SlotMetadata slot)
    {
     // Create mask based on shape type
  Mat mask = Mat.Zeros(source.Rows, source.Cols, MatType.CV_8UC1);

         switch (slot.ShapeType.ToLower())
            {
             case "circle":
 ApplyCircleMask(mask);
  break;
  case "ellipse":
             case "oval":
      ApplyEllipseMask(mask, slot.Rotation);
     break;
        default:
// Rectangle or unknown - fill entire mask
         mask.SetTo(Scalar.White);
  break;
     }

 Mat result = new Mat();
            source.CopyTo(result, mask);

         // Add alpha channel
     Mat[] channels = result.Split();
    Mat[] rgbaChannels;

   if (channels.Length == 3)
         {
                rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
                Cv2.Merge(rgbaChannels, result);
            }

     mask.Dispose();
        foreach (var ch in channels) ch.Dispose();

return result;
}

        private void ApplyCircleMask(Mat mask)
   {
            int centerX = mask.Width / 2;
            int centerY = mask.Height / 2;
            int radius = (int)(Math.Min(mask.Width, mask.Height) / 2);
            Cv2.Circle(mask, new OpenCvSharp.Point(centerX, centerY), radius, Scalar.White, -1);
        }

   private void ApplyEllipseMask(Mat mask, double rotation)
{
            int centerX = mask.Width / 2;
    int centerY = mask.Height / 2;
   int radiusX = mask.Width / 2;
     int radiusY = mask.Height / 2;
          Cv2.Ellipse(mask, new OpenCvSharp.Point(centerX, centerY),
                new OpenCvSharp.Size(radiusX, radiusY),
      rotation, 0, 360, Scalar.White, -1);
        }

        private void ApplyFilter(Func<Mat, Mat>? filterFunc)
        {
            if (_originalSlotImages.Count == 0)
            {
   Console.WriteLine("❌ No original images to apply filter to");
     return;
            }

   Console.WriteLine($"🎨 Applying filter to {_originalSlotImages.Count} INDIVIDUAL slot images...");

        // Dispose current filtered images
     foreach (var mat in _filteredSlotImages) mat?.Dispose();
         _filteredSlotImages.Clear();

    if (filterFunc == null)
 {
        // Reset: clone ORIGINAL images (no filter)
 Console.WriteLine("  ↺ Resetting to original unfiltered images");
  foreach (var original in _originalSlotImages)
     {
   _filteredSlotImages.Add(original.Clone());
   }
         }
else
      {
// Apply filter to each ORIGINAL slot image (not previously filtered)
     for (int i = 0; i < _originalSlotImages.Count; i++)
   {
  var original = _originalSlotImages[i];
 Console.WriteLine($"  Processing slot {i + 1}: {original.Width}x{original.Height}");
   var filtered = filterFunc(original); // Apply filter to ORIGINAL
Console.WriteLine($"  Filtered slot {i + 1}: {filtered.Width}x{filtered.Height}");
   _filteredSlotImages.Add(filtered);
       }
        Console.WriteLine($"  ✅ All {_filteredSlotImages.Count} slots filtered");
}

        // Re-render the composite with FILTERED slots + UNFILTERED frame
        Console.WriteLine("  Calling RenderCompositeFromSlots()...");
   RenderCompositeFromSlots();
      Console.WriteLine("  Filter application complete!");
    }

        private void GrayscaleButton_Click(object sender, RoutedEventArgs e)
   {
   Console.WriteLine("🎨 Applying Grayscale filter");
     ApplyFilter(img =>
            {
       var gray = img.CvtColor(ColorConversionCodes.BGR2GRAY);
                return gray.CvtColor(ColorConversionCodes.GRAY2BGR);
    });
         e.Handled = true; // ✅ Prevent event bubbling
        }

     private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
     Console.WriteLine("↺ Resetting filters");
     ApplyFilter(null);
         e.Handled = true; // ✅ Prevent event bubbling
        }

        private void ColdFilterButton_Click(object sender, RoutedEventArgs e)
        {
      Console.WriteLine("🎨 Applying Cold filter");
     ApplyFilter(ApplyColdEffect);
            e.Handled = true; // ✅ Prevent event bubbling
        }

        private void WarmFilterButton_Click(object sender, RoutedEventArgs e)
        {
     Console.WriteLine("🎨 Applying Warm filter");
     ApplyFilter(ApplyWarmEffect);
            e.Handled = true; // ✅ Prevent event bubbling
    }

  // ✅ Touch event handlers for EditView buttons
        private void GrayscaleButton_TouchDown(object sender, TouchEventArgs e)
{
            GrayscaleButton_Click(sender, e); // Reuse click logic
        e.Handled = true; // Prevent double-firing
        }

 private void ResetButton_TouchDown(object sender, TouchEventArgs e)
        {
      ResetButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

     private void ColdFilterButton_TouchDown(object sender, TouchEventArgs e)
     {
          ColdFilterButton_Click(sender, e); // Reuse click logic
          e.Handled = true; // Prevent double-firing
  }

        private void WarmFilterButton_TouchDown(object sender, TouchEventArgs e)
  {
     WarmFilterButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        private void ContinueButton_TouchDown(object sender, TouchEventArgs e)
     {
         ContinueButton_Click(sender, e); // Reuse click logic
    e.Handled = true; // Prevent double-firing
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

            // Increase Green slightly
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
try
         {
     // Save the filtered composite with frame
        SaveFilteredComposite();
       Console.WriteLine("✅ Saved filtered composite with frame");
        
       // Small delay to ensure file is fully written to disk
        System.Threading.Thread.Sleep(100);
     }
  catch (Exception ex)
  {
         MessageBox.Show($"Failed to save filter changes: {ex.Message}");
    return;
    }

            if (NavigationService != null)
 {
       // ✅ Get print quantity from SessionManager and pass to SendAndPrintView
 int printQuantity = SessionManager.PrintQuantity;
       Console.WriteLine($"📄 Navigating to SendAndPrintView with {printQuantity} copies");
       NavigationService.Navigate(new SendAndPrintView(_imageFilePath, printQuantity));
        }
   e.Handled = true; // ✅ Prevent event bubbling
        }

        private void SaveFilteredComposite()
        {
      if (_metadata == null || _frameTemplate == null)
      {
           // No metadata, just save the filtered image if we have one
              if (_filteredSlotImages.Count > 0)
   {
  var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
  var bitmapSource = _filteredSlotImages[0].ToBitmapSource();
        encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

     using (var fileStream = new FileStream(_imageFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
    {
             encoder.Save(fileStream);
          fileStream.Flush();  // ✅ Ensure data is written
                }
       
        Console.WriteLine($"💾 Saved filtered composite (no frame): {Path.GetFileName(_imageFilePath)}");
   }
 return;
}

// Render and save the filtered composite with frame
        int width = _metadata.TemplateWidth;
      int height = _metadata.TemplateHeight;

            var drawingVisual = new DrawingVisual();
  using (var drawingContext = drawingVisual.RenderOpen())
      {
    // Draw each filtered slot image
   for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
  {
            var slot = _metadata.Slots[i];
  
         var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
     var maskedImage = ApplyShapeMask(processedImage, slot);
     var bitmapSource = maskedImage.ToBitmapSource();

       var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

              if (slot.Rotation != 0)
        {
             drawingContext.PushTransform(new RotateTransform(slot.Rotation,
        slot.X + slot.Width / 2,
   slot.Y + slot.Height / 2));
    }

     drawingContext.DrawImage(bitmapSource, rect);

      if (slot.Rotation != 0)
     {
  drawingContext.Pop();
         }

     processedImage.Dispose();
       maskedImage.Dispose();
           }

   // Draw frame on top
         drawingContext.DrawImage(_frameTemplate, new System.Windows.Rect(0, 0, width, height));
}

            var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
    renderTarget.Render(drawingVisual);
 renderTarget.Freeze();

    // Save as JPG with explicit flush
      var encoder2 = new JpegBitmapEncoder { QualityLevel = 95 };
            encoder2.Frames.Add(BitmapFrame.Create(renderTarget));

  using (var fileStream = new FileStream(_imageFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
         {
    encoder2.Save(fileStream);
         fileStream.Flush();  // ✅ Ensure data is written to disk
      }
       
      Console.WriteLine($"💾 Saved filtered composite with frame: {Path.GetFileName(_imageFilePath)}");
        Console.WriteLine($"   Size: {width}x{height}");
        Console.WriteLine($"   Slots processed: {_filteredSlotImages.Count}");
        }

        private void EditView_Unloaded(object sender, RoutedEventArgs e)
  {
     // Dispose OpenCV resources
    foreach (var mat in _originalSlotImages) mat?.Dispose();
            foreach (var mat in _filteredSlotImages) mat?.Dispose();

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

