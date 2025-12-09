using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input; // ✅ Added for TouchEventArgs
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using PhotoboothApp.Extensions;
using PhotoboothApp.Services;
using PhotoboothApp.Views.SendAndPrint;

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
        private List<Mat> _originalSlotImages = new();
        private List<Mat> _filteredSlotImages = new();

        // ✅ NEW: Add timer expiration tracking
        private bool _isTimerExpired = false;

        // ✅ NEW: Add cancellation token for background tasks
        private CancellationTokenSource? _filterCancellation;

        // ✅ NEW: Lock for thread-safe Mat access
        private readonly object _matLock = new object();

        public EditView(string imageFilePath)
        {
            InitializeComponent();
            _imageFilePath = imageFilePath;
            _sessionFolder = Path.GetDirectoryName(imageFilePath) ?? "";

            this.Loaded += EditView_Loaded;
            this.Unloaded += EditView_Unloaded;

            this.LogInfo($"📝 EditView created for: {Path.GetFileName(_imageFilePath)}");
        }

        private void EditView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                this.LogInfo("📝 EditView loading...");

                // Always reload ORIGINAL photos when page loads
                // This ensures filters are reset if user navigates back from payment
                LoadSession();

                // Subscribe to session timer
                SessionManager.TimerTick += OnSessionTimerTick;
                OnSessionTimerTick(SessionManager.GetRemainingTime());

                // ✅ NEW: Subscribe to timer expiration
                SessionManager.TimerExpired += OnSessionTimerExpired;

                // ✅ NEW: Check if timer already expired before page loaded
                if (SessionManager.IsTimerExpired)
                {
                    this.LogWarning("⏰ Timer already expired when EditView loaded");
                    _isTimerExpired = true;
                    HandleTimerExpiration();
                }
                else
                {
                    this.LogInfo(
                        $"⏱️ EditView loaded with {SessionManager.GetRemainingTime():mm\\:ss} remaining"
                    );
                }
            }
            catch (Exception ex)
            {
                this.LogError("CRITICAL: Error in EditView_Loaded", ex);

                // Navigate to IdleView on critical error
                NavigationService?.Navigate(new Views.Idle.IdleView());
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

        private void HandleTimerExpiration()
        {
            _isTimerExpired = true;

            this.LogWarning("⏰ EditView: Timer expired - auto-saving and proceeding");
            this.LogSessionEvent("TimerExpiredEditView", "Auto-saving and proceeding");

            // Cancel any background filter tasks
            try
            {
                _filterCancellation?.Cancel();
                this.LogInfo("✅ Cancelled background tasks");
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error cancelling tasks: {ex.Message}");
            }

            // Disable all filter buttons
            try
            {
                if (NormalFilterButton != null)
                    NormalFilterButton.IsEnabled = false;
                if (BnWFilterButton != null)
                    BnWFilterButton.IsEnabled = false;
                if (ColdFilterButton != null)
                    ColdFilterButton.IsEnabled = false;
                if (WarmFilterButton != null)
                    WarmFilterButton.IsEnabled = false;
                if (NextButton != null)
                    NextButton.IsEnabled = false;
                this.LogInfo("✅ Disabled filter buttons");
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error disabling buttons: {ex.Message}");
            }

            //// Show expiration message
            //MessageBox.Show(
            //    "⏰ Session time expired!\n\nAuto-saving your current edits and proceeding to printing...",
            //    "Session Timeout",
            //    MessageBoxButton.OK,
            //    MessageBoxImage.Information);

            // Auto-save and proceed (with recovery on failure)
            try
            {
                SaveFilteredComposite();
                this.LogInfo("✅ Auto-saved filtered composite due to timeout");

                System.Threading.Thread.Sleep(100);

                // Auto-proceed to SendAndPrintView
                if (NavigationService != null)
                {
                    int printQuantity = SessionManager.PrintQuantity;
                    if (printQuantity <= 0)
                        printQuantity = 1;

                    this.LogInfo(
                        $"⏰ Auto-navigating to SendAndPrintView with {printQuantity} copies"
                    );
                    NavigationService.Navigate(new SendAndPrintView(_imageFilePath, printQuantity));
                }
            }
            catch (Exception ex)
            {
                // On failure, attempt a safe refresh so operator can retry
                this.LogError("Error during auto-save on timeout", ex);

                // Inform operator and attempt to reload session UI
                //MessageBox.Show(
                //    $"Error saving: {ex.Message}\n\nThe editor will attempt to refresh so you can retry.",
                //    "Save Error",
                //    MessageBoxButton.OK,
                //    MessageBoxImage.Warning);

                try
                {
                    // Reload session data on the same page (rebuild internal state)
                    // This avoids navigating to a fresh EditView which could immediately retrigger timeout handling
                    _isTimerExpired = false; // allow interaction after refresh so operator can retry
                    LoadSession();

                    // Re-enable UI so user can try again (filters/navigation)
                    try
                    {
                        if (NormalFilterButton != null)
                            NormalFilterButton.IsEnabled = true;
                        if (BnWFilterButton != null)
                            BnWFilterButton.IsEnabled = true;
                        if (ColdFilterButton != null)
                            ColdFilterButton.IsEnabled = true;
                        if (WarmFilterButton != null)
                            WarmFilterButton.IsEnabled = true;
                        if (NextButton != null)
                            NextButton.IsEnabled = true;
                    }
                    catch (Exception btnEx)
                    {
                        this.LogWarning(
                            $"Error re-enabling buttons after refresh: {btnEx.Message}"
                        );
                    }

                    this.LogInfo("✅ EditView refreshed after save failure; operator may retry.");
                }
                catch (Exception reloadEx)
                {
                    this.LogError("Failed to refresh EditView after save failure", reloadEx);

                    MessageBox.Show(
                        "A recovery attempt failed. Returning to the idle screen.",
                        "Recovery Failed",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );

                    // Fallback: leave to IdleView to avoid stuck state
                    NavigationService?.Navigate(new Views.Idle.IdleView());
                }
            }
        }

        private void LoadSession()
        {
            try
            {
                // Clear existing data first
                this.LogInfo(
                    $"🔄 Loading session - resetting to original photos from {_sessionFolder}"
                );

                // ✅ Thread-safe disposal
                lock (_matLock)
                {
                    // Dispose old images
                    foreach (var mat in _originalSlotImages)
                        mat?.Dispose();
                    foreach (var mat in _filteredSlotImages)
                        mat?.Dispose();
                    _originalSlotImages.Clear();
                    _filteredSlotImages.Clear();
                }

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
                    this.LogInfo($"✅ Found metadata: {Path.GetFileName(metadataPath)}");
                    LoadFromMetadata(metadataPath);
                }
                else
                {
                    this.LogWarning(
                        $"❌ No metadata found in {_sessionFolder} - Filter system will NOT work without metadata!"
                    );
                    LoadCompositeOnly();
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error loading session", ex);
                MessageBox.Show(
                    $"Error loading session: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                LoadCompositeOnly();
            }
        }

        private void LoadFromMetadata(string metadataPath)
        {
            string json = File.ReadAllText(metadataPath);
            _metadata = JsonSerializer.Deserialize<SessionMetadata>(json);

            if (_metadata == null)
            {
                this.LogWarning("❌ Failed to deserialize metadata");
                LoadCompositeOnly();
                return;
            }

            this.LogInfo(
                $"✅ Metadata loaded: Frame={Path.GetFileName(_metadata.FramePath)}, Template={_metadata.TemplateWidth}x{_metadata.TemplateHeight}, Slots={_metadata.Slots.Count}"
            );

            // Load frame template
            if (File.Exists(_metadata.FramePath))
            {
                _frameTemplate = new BitmapImage(new Uri(_metadata.FramePath, UriKind.Absolute));
                this.LogInfo(
                    $"✅ Loaded frame template: {Path.GetFileName(_metadata.FramePath)} ({_frameTemplate.PixelWidth}x{_frameTemplate.PixelHeight})"
                );
            }
            else
            {
                this.LogWarning($"❌ Frame template not found: {_metadata.FramePath}");
            }

            // Load ORIGINAL individual slot photos (photo_*.jpg)
            var photoFiles = Directory
                .GetFiles(_sessionFolder, "photo_*.jpg")
                .Where(f => !f.Contains("_original") && !f.Contains("_filtered"))
                .OrderBy(f => f)
                .ToList();

            this.LogInfo($"📸 Found {photoFiles.Count} slot photos");

            lock (_matLock)
            {
                foreach (var photoFile in photoFiles)
                {
                    var mat = Cv2.ImRead(photoFile, ImreadModes.Color);
                    if (mat.Empty())
                    {
                        this.LogWarning($"❌ Failed to load: {Path.GetFileName(photoFile)}");
                        continue;
                    }
                    _originalSlotImages.Add(mat);
                    _filteredSlotImages.Add(mat.Clone());
                    this.LogInfo(
                        $"✅ Loaded: {Path.GetFileName(photoFile)} ({mat.Width}x{mat.Height})"
                    );
                }
            }

            this.LogInfo($"Total loaded: {_originalSlotImages.Count} images");

            // Render composite with frame
            RenderCompositeFromSlots();
        }

        private void LoadCompositeOnly()
        {
            // Fallback: just show the final composite
            if (File.Exists(_imageFilePath))
            {
                var mat = Cv2.ImRead(_imageFilePath, ImreadModes.Color);
                lock (_matLock)
                {
                    _originalSlotImages.Add(mat);
                    _filteredSlotImages.Add(mat.Clone());
                }

                FinalPhotoImage.Source = mat.ToBitmapSource();
                this.LogInfo("✅ Loaded composite image (no filter support)");
            }
        }

        // private void RenderCompositeFromSlots()
        // {
        //     if (_metadata == null || _frameTemplate == null)
        //     {
        //         this.LogWarning(
        //             $"❌ Cannot render composite - Metadata: {_metadata != null}, Frame: {_frameTemplate != null}"
        //         );
        //         return;
        //     }

        //     lock (_matLock)
        //     {
        //         if (_filteredSlotImages.Count == 0)
        //         {
        //             this.LogWarning("❌ Cannot render composite: No filtered images");
        //             return;
        //         }

        //         this.LogInfo(
        //             $"🎨 Rendering composite: Template {_metadata.TemplateWidth}x{_metadata.TemplateHeight}, Images: {_filteredSlotImages.Count}, Slots: {_metadata.Slots.Count}"
        //         );

        //         int width = _metadata.TemplateWidth;
        //         int height = _metadata.TemplateHeight;

        //         var drawingVisual = new DrawingVisual();
        //         using (var drawingContext = drawingVisual.RenderOpen())
        //         {
        //             // Draw each FILTERED slot image
        //             for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
        //             {
        //                 var slot = _metadata.Slots[i];
        //                 this.LogInfo(
        //                     $"  Rendering slot {i + 1}: pos=({slot.X:F0}, {slot.Y:F0}) size={slot.Width:F0}x{slot.Height:F0} rotation={slot.Rotation:F1}°"
        //                 );

        //                 // Process FILTERED image for slot
        //                 var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
        //                 var maskedImage = ApplyShapeMask(processedImage, slot);
        //                 var bitmapSource = maskedImage.ToBitmapSource();

        //                 var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

        //                 if (slot.Rotation != 0)
        //                 {
        //                     double centerX = slot.X + (slot.Width / 2);
        //                     double centerY = slot.Y + (slot.Height / 2);
        //                     drawingContext.PushTransform(
        //                         new RotateTransform(slot.Rotation, centerX, centerY)
        //                     );
        //                 }

        //                 drawingContext.DrawImage(bitmapSource, rect);

        //                 if (slot.Rotation != 0)
        //                 {
        //                     drawingContext.Pop();
        //                 }

        //                 processedImage.Dispose();
        //                 maskedImage.Dispose();
        //             }

        //             // Draw frame template on top
        //             drawingContext.DrawImage(
        //                 _frameTemplate,
        //                 new System.Windows.Rect(0, 0, width, height)
        //             );
        //         }

        //         var renderTarget = new RenderTargetBitmap(
        //             width,
        //             height,
        //             96,
        //             96,
        //             PixelFormats.Pbgra32
        //         );
        //         renderTarget.Render(drawingVisual);
        //         renderTarget.Freeze();

        //         FinalPhotoImage.Source = renderTarget;
        //         this.LogInfo($"✅ Composite rendered and displayed with rotations!");
        //     }
        // }
        private void RenderCompositeFromSlots()
        {
            if (_metadata == null || _frameTemplate == null)
            {
                this.LogWarning(
                    $"❌ Cannot render composite - Metadata: {_metadata != null}, Frame: {_frameTemplate != null}"
                );
                return;
            }

            // ✅ FIX: Dispose old image source before rendering new one
            if (FinalPhotoImage.Source is BitmapSource oldSource)
            {
                FinalPhotoImage.Source = null;
                // Allow GC to collect old bitmap
                oldSource = null;
            }

            lock (_matLock)
            {
                if (_filteredSlotImages.Count == 0)
                {
                    this.LogWarning("❌ Cannot render composite: No filtered images");
                    return;
                }

                this.LogInfo(
                    $"🎨 Rendering composite: Template {_metadata.TemplateWidth}x{_metadata.TemplateHeight}, Images: {_filteredSlotImages.Count}, Slots: {_metadata.Slots.Count}"
                );

                int width = _metadata.TemplateWidth;
                int height = _metadata.TemplateHeight;

                var drawingVisual = new DrawingVisual();

                // ✅ FIX: Track and dispose temporary bitmaps
                List<Mat> tempMats = new List<Mat>();

                try
                {
                    using (var drawingContext = drawingVisual.RenderOpen())
                    {
                        // Draw each FILTERED slot image
                        for (
                            int i = 0;
                            i < _filteredSlotImages.Count && i < _metadata.Slots.Count;
                            i++
                        )
                        {
                            var slot = _metadata.Slots[i];
                            this.LogInfo(
                                $"  Rendering slot {i + 1}: pos=({slot.X:F0}, {slot.Y:F0}) size={slot.Width:F0}x{slot.Height:F0} rotation={slot.Rotation:F1}°"
                            );

                            // Process FILTERED image for slot
                            var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
                            tempMats.Add(processedImage);

                            var maskedImage = ApplyShapeMask(processedImage, slot);
                            tempMats.Add(maskedImage);

                            var bitmapSource = maskedImage.ToBitmapSource();
                            bitmapSource.Freeze();

                            var rect = new System.Windows.Rect(
                                slot.X,
                                slot.Y,
                                slot.Width,
                                slot.Height
                            );

                            if (slot.Rotation != 0)
                            {
                                double centerX = slot.X + (slot.Width / 2);
                                double centerY = slot.Y + (slot.Height / 2);
                                drawingContext.PushTransform(
                                    new RotateTransform(slot.Rotation, centerX, centerY)
                                );
                            }

                            drawingContext.DrawImage(bitmapSource, rect);

                            if (slot.Rotation != 0)
                            {
                                drawingContext.Pop();
                            }

                            // ✅ FIX: Clear bitmap reference immediately
                            bitmapSource = null;
                        }

                        // Draw frame template on top
                        drawingContext.DrawImage(
                            _frameTemplate,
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

                    FinalPhotoImage.Source = renderTarget;
                    this.LogInfo($"✅ Composite rendered and displayed with rotations!");
                }
                finally
                {
                    // ✅ FIX: Always dispose temporary Mats
                    foreach (var mat in tempMats)
                    {
                        mat?.Dispose();
                    }
                    tempMats.Clear();
                }
            }
        }

        private Mat ProcessImageForSlot(Mat source, SlotMetadata slot)
        {
            double slotAspectRatio = slot.Width / slot.Height;
            return CropToAspectRatio(source, slotAspectRatio);
        }

        private Mat CropToAspectRatio(Mat source, double targetAspectRatio)
        {
            double sourceAspectRatio = (double)source.Width / source.Height;

            int cropX = 0,
                cropY = 0,
                cropWidth = source.Width,
                cropHeight = source.Height;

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

        // private Mat ApplyShapeMask(Mat source, SlotMetadata slot)
        // {
        //     Mat mask = Mat.Zeros(source.Rows, source.Cols, MatType.CV_8UC1);

        //     switch (slot.ShapeType.ToLower())
        //     {
        //         case "circle":
        //             ApplyCircleMask(mask);
        //             break;
        //         case "ellipse":
        //         case "oval":
        //             ApplyEllipseMask(mask, slot.Rotation);
        //             break;
        //         default:
        //             mask.SetTo(Scalar.White);
        //             break;
        //     }

        //     Mat result = new Mat();
        //     source.CopyTo(result, mask);

        //     Mat[] channels = result.Split();
        //     Mat[] rgbaChannels;

        //     if (channels.Length == 3)
        //     {
        //         rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
        //         Cv2.Merge(rgbaChannels, result);
        //     }

        //     mask.Dispose();
        //     foreach (var ch in channels)
        //         ch.Dispose();

        //     return result;
        // }
        private Mat ApplyShapeMask(Mat source, SlotMetadata slot)
        {
            Mat? mask = null;
            Mat? result = null;
            Mat[]? channels = null;

            try
            {
                mask = Mat.Zeros(source.Rows, source.Cols, MatType.CV_8UC1);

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
                        mask.SetTo(Scalar.White);
                        break;
                }

                result = new Mat();
                source.CopyTo(result, mask);

                channels = result.Split();
                Mat[] rgbaChannels;

                if (channels.Length == 3)
                {
                    rgbaChannels = new Mat[] { channels[0], channels[1], channels[2], mask };
                    Cv2.Merge(rgbaChannels, result);
                }

                return result;
            }
            finally
            {
                // ✅ FIX: Guaranteed cleanup
                mask?.Dispose();

                if (channels != null)
                {
                    foreach (var ch in channels)
                        ch?.Dispose();
                }
            }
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
            Cv2.Ellipse(
                mask,
                new OpenCvSharp.Point(centerX, centerY),
                new OpenCvSharp.Size(radiusX, radiusY),
                rotation,
                0,
                360,
                Scalar.White,
                -1
            );
        }

        private void ApplyFilter(Func<Mat, Mat>? filterFunc)
        {
            // ✅ Check if timer expired
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Filter blocked - timer expired");
                MessageBox.Show(
                    "Session time expired. Filters are disabled.",
                    "Session Expired",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
                return;
            }

            lock (_matLock)
            {
                if (_originalSlotImages.Count == 0)
                {
                    this.LogWarning("❌ No original images to apply filter to");
                    return;
                }
            }

            // ✅ Cancel any existing filter operation
            _filterCancellation?.Cancel();
            _filterCancellation?.Dispose();
            _filterCancellation = new CancellationTokenSource();
            var token = _filterCancellation.Token;

            ShowLoadingOverlay();

            //     _ = Task.Run(
            //         () =>
            //         {
            //             try
            //             {
            //                 // ✅ Check cancellation at start
            //                 token.ThrowIfCancellationRequested();

            //                 this.LogInfo(
            //                     $"🎨 Applying filter to {_originalSlotImages.Count} INDIVIDUAL slot images..."
            //                 );

            //                 List<Mat> newFilteredImages = new List<Mat>();

            //                 if (filterFunc == null)
            //                 {
            //                     this.LogInfo("↺ Resetting to original unfiltered images");
            //                     lock (_matLock)
            //                     {
            //                         foreach (var original in _originalSlotImages)
            //                         {
            //                             token.ThrowIfCancellationRequested();
            //                             newFilteredImages.Add(original.Clone());
            //                         }
            //                     }
            //                 }
            //                 else
            //                 {
            //                     lock (_matLock)
            //                     {
            //                         for (int i = 0; i < _originalSlotImages.Count; i++)
            //                         {
            //                             token.ThrowIfCancellationRequested();

            //                             var original = _originalSlotImages[i];
            //                             this.LogInfo(
            //                                 $"  Processing slot {i + 1}: {original.Width}x{original.Height}"
            //                             );
            //                             var filtered = filterFunc(original);
            //                             this.LogInfo(
            //                                 $"  Filtered slot {i + 1}: {filtered.Width}x{filtered.Height}"
            //                             );
            //                             newFilteredImages.Add(filtered);
            //                         }
            //                     }
            //                     this.LogInfo($"✅ All {newFilteredImages.Count} slots filtered");
            //                 }

            //                 // ✅ Check cancellation before updating
            //                 token.ThrowIfCancellationRequested();

            //                 // Replace filtered images
            //                 lock (_matLock)
            //                 {
            //                     foreach (var mat in _filteredSlotImages)
            //                         mat?.Dispose();
            //                     _filteredSlotImages.Clear();
            //                     _filteredSlotImages.AddRange(newFilteredImages);
            //                 }

            //                 // ✅ Check cancellation before UI update
            //                 if (!token.IsCancellationRequested)
            //                 {
            //                     Dispatcher.Invoke(() =>
            //                     {
            //                         try
            //                         {
            //                             this.LogInfo("Rendering composite with new filters...");
            //                             RenderCompositeFromSlots();
            //                             this.LogInfo("✅ Filter application complete!");
            //                             HideLoadingOverlay();
            //                         }
            //                         catch (Exception ex)
            //                         {
            //                             this.LogError("Error in UI update", ex);
            //                             HideLoadingOverlay();
            //                         }
            //                     });
            //                 }
            //             }
            //             catch (OperationCanceledException)
            //             {
            //                 this.LogInfo("⚠️ Filter operation cancelled");
            //                 Dispatcher.Invoke(() => HideLoadingOverlay());
            //             }
            //             catch (Exception ex)
            //             {
            //                 this.LogError("Error applying filter", ex);
            //                 Dispatcher.Invoke(() =>
            //                 {
            //                     HideLoadingOverlay();
            //                     MessageBox.Show(
            //                         $"Error applying filter: {ex.Message}",
            //                         "Error",
            //                         MessageBoxButton.OK,
            //                         MessageBoxImage.Error
            //                     );
            //                 });
            //             }
            //         },
            //         token
            //     );
            // }
            _ = Task.Run(
                () =>
                {
                    List<Mat>? newFilteredImages = null;

                    try
                    {
                        token.ThrowIfCancellationRequested();

                        this.LogInfo(
                            $"🎨 Applying filter to {_originalSlotImages.Count} INDIVIDUAL slot images..."
                        );

                        newFilteredImages = new List<Mat>();

                        if (filterFunc == null)
                        {
                            this.LogInfo("↺ Resetting to original unfiltered images");
                            lock (_matLock)
                            {
                                foreach (var original in _originalSlotImages)
                                {
                                    token.ThrowIfCancellationRequested();
                                    newFilteredImages.Add(original.Clone());
                                }
                            }
                        }
                        else
                        {
                            lock (_matLock)
                            {
                                for (int i = 0; i < _originalSlotImages.Count; i++)
                                {
                                    token.ThrowIfCancellationRequested();

                                    var original = _originalSlotImages[i];
                                    this.LogInfo(
                                        $"  Processing slot {i + 1}: {original.Width}x{original.Height}"
                                    );
                                    var filtered = filterFunc(original);
                                    this.LogInfo(
                                        $"  Filtered slot {i + 1}: {filtered.Width}x{filtered.Height}"
                                    );
                                    newFilteredImages.Add(filtered);

                                    // ✅ FIX: GC after every 2 images
                                    if ((i + 1) % 2 == 0)
                                    {
                                        GC.Collect(1, GCCollectionMode.Optimized, false);
                                    }
                                }
                            }
                            this.LogInfo($"✅ All {newFilteredImages.Count} slots filtered");
                        }

                        token.ThrowIfCancellationRequested();

                        // Replace filtered images
                        lock (_matLock)
                        {
                            foreach (var mat in _filteredSlotImages)
                                mat?.Dispose();
                            _filteredSlotImages.Clear();
                            _filteredSlotImages.AddRange(newFilteredImages);
                            newFilteredImages = null; // Prevent disposal in catch block
                        }

                        if (!token.IsCancellationRequested)
                        {
                            Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    this.LogInfo("Rendering composite with new filters...");
                                    RenderCompositeFromSlots();
                                    this.LogInfo("✅ Filter application complete!");
                                    HideLoadingOverlay();
                                }
                                catch (Exception ex)
                                {
                                    this.LogError("Error in UI update", ex);
                                    HideLoadingOverlay();
                                }
                            });
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        this.LogInfo("⚠️ Filter operation cancelled");

                        // ✅ FIX: Dispose partial results on cancellation
                        if (newFilteredImages != null)
                        {
                            foreach (var mat in newFilteredImages)
                                mat?.Dispose();
                        }

                        Dispatcher.Invoke(() => HideLoadingOverlay());
                    }
                    catch (Exception ex)
                    {
                        this.LogError("Error applying filter", ex);

                        // ✅ FIX: Dispose on error
                        if (newFilteredImages != null)
                        {
                            foreach (var mat in newFilteredImages)
                                mat?.Dispose();
                        }

                        Dispatcher.Invoke(() =>
                        {
                            HideLoadingOverlay();
                            MessageBox.Show(
                                $"Error applying filter: {ex.Message}",
                                "Error",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error
                            );
                        });
                    }
                },
                token
            );
        }

        private void ShowLoadingOverlay()
        {
            Dispatcher.Invoke(() =>
            {
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Visible;
                    this.LogInfo("🔄 Loading overlay shown");
                }
            });
        }

        private void HideLoadingOverlay()
        {
            Dispatcher.Invoke(() =>
            {
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    this.LogInfo("✅ Loading overlay hidden");
                }
            });
        }

        private void GrayscaleButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Grayscale blocked - timer expired");
                return;
            }

            this.LogUserAction("FilterApplied", "Grayscale");
            this.LogInfo("🎨 Applying Grayscale filter");
            ApplyFilter(img =>
            {
                var gray = img.CvtColor(ColorConversionCodes.BGR2GRAY);
                return gray.CvtColor(ColorConversionCodes.GRAY2BGR);
            });
            e.Handled = true;
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Reset blocked - timer expired");
                return;
            }

            this.LogUserAction("FilterReset", "Reset");
            this.LogInfo("↺ Resetting filters");
            ApplyFilter(null);
            e.Handled = true;
        }

        private void ColdFilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Cold filter blocked - timer expired");
                return;
            }

            this.LogUserAction("FilterApplied", "Cold");
            this.LogInfo("🎨 Applying Cold filter");
            ApplyFilter(ApplyColdEffect);
            e.Handled = true;
        }

        private void WarmFilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Warm filter blocked - timer expired");
                return;
            }

            this.LogUserAction("FilterApplied", "Warm");
            this.LogInfo("🎨 Applying Warm filter");
            ApplyFilter(ApplyWarmEffect);
            e.Handled = true;
        }

        // ✅ Touch event handlers
        private void GrayscaleButton_TouchDown(object sender, TouchEventArgs e)
        {
            GrayscaleButton_Click(sender, e);
            e.Handled = true;
        }

        private void ResetButton_TouchDown(object sender, TouchEventArgs e)
        {
            ResetButton_Click(sender, e);
            e.Handled = true;
        }

        private void ColdFilterButton_TouchDown(object sender, TouchEventArgs e)
        {
            ColdFilterButton_Click(sender, e);
            e.Handled = true;
        }

        private void WarmFilterButton_TouchDown(object sender, TouchEventArgs e)
        {
            WarmFilterButton_Click(sender, e);
            e.Handled = true;
        }

        private void ContinueButton_TouchDown(object sender, TouchEventArgs e)
        {
            ContinueButton_Click(sender, e);
            e.Handled = true;
        }

        // private Mat ApplyColdEffect(Mat input)
        // {
        //     Mat result = input.Clone();
        //     Mat[] channels = Cv2.Split(result);

        //     channels[0] = channels[0] * 1.15;
        //     Cv2.Threshold(channels[0], channels[0], 255, 255, ThresholdTypes.Trunc);
        //     channels[2] = channels[2] * 0.85;

        //     Cv2.Merge(channels, result);
        //     foreach (var ch in channels)
        //         ch.Dispose();
        //     return result;
        // }

        // private Mat ApplyWarmEffect(Mat input)
        // {
        //     Mat result = input.Clone();
        //     Mat[] channels = Cv2.Split(result);

        //     channels[2] = channels[2] * 1.15;
        //     Cv2.Threshold(channels[2], channels[2], 255, 255, ThresholdTypes.Trunc);
        //     channels[1] = channels[1] * 1.05;
        //     Cv2.Threshold(channels[1], channels[1], 255, 255, ThresholdTypes.Trunc);
        //     channels[0] = channels[0] * 0.85;

        //     Cv2.Merge(channels, result);
        //     foreach (var ch in channels)
        //         ch.Dispose();
        //     return result;
        // }
        private Mat ApplyColdEffect(Mat input)
        {
            Mat? result = null;
            Mat[]? channels = null;

            try
            {
                result = input.Clone();
                channels = Cv2.Split(result);

                channels[0] = channels[0] * 1.15;
                Cv2.Threshold(channels[0], channels[0], 255, 255, ThresholdTypes.Trunc);
                channels[2] = channels[2] * 0.85;

                Cv2.Merge(channels, result);

                return result;
            }
            finally
            {
                // ✅ FIX: Dispose channel Mats
                if (channels != null)
                {
                    foreach (var ch in channels)
                        ch?.Dispose();
                }
            }
        }

        private Mat ApplyWarmEffect(Mat input)
        {
            Mat? result = null;
            Mat[]? channels = null;

            try
            {
                result = input.Clone();
                channels = Cv2.Split(result);

                channels[2] = channels[2] * 1.15;
                Cv2.Threshold(channels[2], channels[2], 255, 255, ThresholdTypes.Trunc);
                channels[1] = channels[1] * 1.05;
                Cv2.Threshold(channels[1], channels[1], 255, 255, ThresholdTypes.Trunc);
                channels[0] = channels[0] * 0.85;

                Cv2.Merge(channels, result);

                return result;
            }
            finally
            {
                // ✅ FIX: Dispose channel Mats
                if (channels != null)
                {
                    foreach (var ch in channels)
                        ch?.Dispose();
                }
            }
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTimerExpired)
            {
                this.LogWarning("⏰ Continue blocked - timer expired");
                return;
            }

            this.LogUserAction("ButtonClicked", "ContinueButton");

            try
            {
                // Cancel any pending filter operations
                _filterCancellation?.Cancel();

                // Save the filtered composite with frame
                SaveFilteredComposite();
                this.LogInfo("✅ Saved filtered composite with frame");

                System.Threading.Thread.Sleep(100);
            }
            catch (Exception ex)
            {
                this.LogError("Error saving composite", ex);
                MessageBox.Show($"Failed to save filter changes: {ex.Message}");
                return;
            }

            if (NavigationService != null)
            {
                int printQuantity = SessionManager.PrintQuantity;
                this.LogInfo(
                    $"📄 Navigating to SendAndPrintView with {printQuantity} copies (from SessionManager)"
                );

                if (printQuantity <= 0)
                {
                    this.LogWarning($"Invalid print quantity ({printQuantity}), defaulting to 1");
                    printQuantity = 1;
                }

                NavigationService.Navigate(new SendAndPrintView(_imageFilePath, printQuantity));
            }
            e.Handled = true;
        }

        // private void SaveFilteredComposite()
        // {
        //     if (_metadata == null || _frameTemplate == null)
        //     {
        //         // No metadata, just save the filtered image if we have one
        //         lock (_matLock)
        //         {
        //             if (_filteredSlotImages.Count > 0)
        //             {
        //                 var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
        //                 var bitmapSource = _filteredSlotImages[0].ToBitmapSource();
        //                 encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

        //                 using (
        //                     var fileStream = new FileStream(
        //                         _imageFilePath,
        //                         FileMode.Create,
        //                         FileAccess.Write,
        //                         FileShare.None
        //                     )
        //                 )
        //                 {
        //                     encoder.Save(fileStream);
        //                     fileStream.Flush();
        //                 }

        //                 this.LogInfo(
        //                     $"💾 Saved filtered composite (no frame): {Path.GetFileName(_imageFilePath)}"
        //                 );
        //             }
        //         }
        //         return;
        //     }

        //     // Render and save the filtered composite with frame
        //     int width = _metadata.TemplateWidth;
        //     int height = _metadata.TemplateHeight;

        //     var drawingVisual = new DrawingVisual();
        //     using (var drawingContext = drawingVisual.RenderOpen())
        //     {
        //         lock (_matLock)
        //         {
        //             // Draw each filtered slot image
        //             for (int i = 0; i < _filteredSlotImages.Count && i < _metadata.Slots.Count; i++)
        //             {
        //                 var slot = _metadata.Slots[i];

        //                 var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
        //                 var maskedImage = ApplyShapeMask(processedImage, slot);
        //                 var bitmapSource = maskedImage.ToBitmapSource();

        //                 var rect = new System.Windows.Rect(slot.X, slot.Y, slot.Width, slot.Height);

        //                 if (slot.Rotation != 0)
        //                 {
        //                     double centerX = slot.X + (slot.Width / 2);
        //                     double centerY = slot.Y + (slot.Height / 2);
        //                     drawingContext.PushTransform(
        //                         new RotateTransform(slot.Rotation, centerX, centerY)
        //                     );
        //                 }

        //                 drawingContext.DrawImage(bitmapSource, rect);

        //                 if (slot.Rotation != 0)
        //                 {
        //                     drawingContext.Pop();
        //                 }

        //                 processedImage.Dispose();
        //                 maskedImage.Dispose();
        //             }
        //         }

        //         // Draw frame on top
        //         drawingContext.DrawImage(
        //             _frameTemplate,
        //             new System.Windows.Rect(0, 0, width, height)
        //         );
        //     }

        //     var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        //     renderTarget.Render(drawingVisual);
        //     renderTarget.Freeze();

        //     // Save as JPG with explicit flush
        //     var encoder2 = new JpegBitmapEncoder { QualityLevel = 95 };
        //     encoder2.Frames.Add(BitmapFrame.Create(renderTarget));

        //     using (
        //         var fileStream = new FileStream(
        //             _imageFilePath,
        //             FileMode.Create,
        //             FileAccess.Write,
        //             FileShare.None
        //         )
        //     )
        //     {
        //         encoder2.Save(fileStream);
        //         fileStream.Flush();
        //     }

        //     this.LogInfo(
        //         $"💾 Saved filtered composite with frame and rotations: {Path.GetFileName(_imageFilePath)} ({width}x{height}, {_filteredSlotImages.Count} slots)"
        //     );
        // }

        private void SaveFilteredComposite()
        {
            if (_metadata == null || _frameTemplate == null)
            {
                lock (_matLock)
                {
                    if (_filteredSlotImages.Count > 0)
                    {
                        var encoder = new JpegBitmapEncoder { QualityLevel = 95 };
                        var bitmapSource = _filteredSlotImages[0].ToBitmapSource();
                        bitmapSource.Freeze();
                        encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

                        using (
                            var fileStream = new FileStream(
                                _imageFilePath,
                                FileMode.Create,
                                FileAccess.Write,
                                FileShare.None
                            )
                        )
                        {
                            encoder.Save(fileStream);
                            fileStream.Flush();
                        }

                        this.LogInfo(
                            $"💾 Saved filtered composite (no frame): {Path.GetFileName(_imageFilePath)}"
                        );
                    }
                }
                return;
            }

            int width = _metadata.TemplateWidth;
            int height = _metadata.TemplateHeight;

            var drawingVisual = new DrawingVisual();

            // ✅ FIX: Track temp resources
            List<Mat> tempMats = new List<Mat>();

            try
            {
                using (var drawingContext = drawingVisual.RenderOpen())
                {
                    lock (_matLock)
                    {
                        for (
                            int i = 0;
                            i < _filteredSlotImages.Count && i < _metadata.Slots.Count;
                            i++
                        )
                        {
                            var slot = _metadata.Slots[i];

                            var processedImage = ProcessImageForSlot(_filteredSlotImages[i], slot);
                            tempMats.Add(processedImage);

                            var maskedImage = ApplyShapeMask(processedImage, slot);
                            tempMats.Add(maskedImage);

                            var bitmapSource = maskedImage.ToBitmapSource();
                            bitmapSource.Freeze();

                            var rect = new System.Windows.Rect(
                                slot.X,
                                slot.Y,
                                slot.Width,
                                slot.Height
                            );

                            if (slot.Rotation != 0)
                            {
                                double centerX = slot.X + (slot.Width / 2);
                                double centerY = slot.Y + (slot.Height / 2);
                                drawingContext.PushTransform(
                                    new RotateTransform(slot.Rotation, centerX, centerY)
                                );
                            }

                            drawingContext.DrawImage(bitmapSource, rect);

                            if (slot.Rotation != 0)
                            {
                                drawingContext.Pop();
                            }
                        }
                    }

                    drawingContext.DrawImage(
                        _frameTemplate,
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

                var encoder2 = new JpegBitmapEncoder { QualityLevel = 95 };
                encoder2.Frames.Add(BitmapFrame.Create(renderTarget));

                using (
                    var fileStream = new FileStream(
                        _imageFilePath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None
                    )
                )
                {
                    encoder2.Save(fileStream);
                    fileStream.Flush();
                }

                this.LogInfo(
                    $"💾 Saved filtered composite with frame and rotations: {Path.GetFileName(_imageFilePath)} ({width}x{height}, {_filteredSlotImages.Count} slots)"
                );
            }
            finally
            {
                // ✅ FIX: Always cleanup temp Mats
                foreach (var mat in tempMats)
                {
                    mat?.Dispose();
                }
                tempMats.Clear();
            }
        }

        private void EditView_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📝 EditView unloading...");

            try
            {
                // ✅ Cancel background tasks first
                _filterCancellation?.Cancel();
                _filterCancellation?.Dispose();
                _filterCancellation = null;
                this.LogInfo("✅ Cancelled background tasks");

                // ✅ Thread-safe disposal of OpenCV resources
                lock (_matLock)
                {
                    foreach (var mat in _originalSlotImages)
                        mat?.Dispose();
                    foreach (var mat in _filteredSlotImages)
                        mat?.Dispose();
                    _originalSlotImages.Clear();
                    _filteredSlotImages.Clear();
                    this.LogInfo("✅ Disposed OpenCV resources");
                }

                // Unsubscribe from session timer
                SessionManager.TimerTick -= OnSessionTimerTick;
                SessionManager.TimerExpired -= OnSessionTimerExpired;
                this.LogInfo("✅ Unsubscribed from events");
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error during unload: {ex.Message}");
            }

            this.LogInfo("📝 EditView unloaded successfully");
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    if (SessionTimerText != null)
                    {
                        SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
                    }
                });
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error updating timer: {ex.Message}");
            }
        }
    }
}
