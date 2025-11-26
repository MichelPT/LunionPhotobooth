using PhotoboothApp.Extensions;
using PhotoboothApp.Views.QRCodeDownload;
using System;
using System.IO;
using System.Printing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Xps;

namespace PhotoboothApp.Views.SendAndPrint
{
    public partial class SendAndPrintView : Page
    {
        private readonly string _finalImagePath;
        private readonly int _printQuantity;
        private PrintQueue? _defaultPrinter;
        private readonly bool _isTimerExpired;

        public SendAndPrintView(string finalImagePath, int printQuantity = 1)
        {
            InitializeComponent();
            _finalImagePath = finalImagePath;
            _printQuantity = printQuantity;
            _isTimerExpired = SessionManager.IsTimerExpired;
            this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;

            this.LogInfo($"📄 SendAndPrintView initialized with {_printQuantity} copies");
            this.LogInfo($"   Image: {Path.GetFileName(_finalImagePath)}");
            this.LogInfo($"   Timer expired: {_isTimerExpired}");
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📄 SendAndPrintView loading...");
            this.LogSessionEvent("PageLoaded", $"SendAndPrintView - Print: {_printQuantity} copies");

            // Load and display the final image
            if (File.Exists(_finalImagePath))
            {
                // Force reload the image file (don't use cache)
                // This ensures we see the latest filtered version from EditView
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(_finalImagePath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;  // Load into memory
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;  // ✅ Ignore cache!
                bitmap.EndInit();
                bitmap.Freeze();

                FinalImagePreview.Source = bitmap;
                this.LogInfo($"✅ Loaded final image: {Path.GetFileName(_finalImagePath)}");
            }
            else
            {
                this.LogError($"Image file not found: {_finalImagePath}");
            }

            // Initialize default printer
            InitializeDefaultPrinter();

            // Subscribe to session timer
            SessionManager.TimerTick += OnSessionTimerTick;
            OnSessionTimerTick(SessionManager.GetRemainingTime());

            // ✅ NEW: Hide back button if timer expired
            if (_isTimerExpired && BackButton != null)
            {
                BackButton.Visibility = Visibility.Collapsed;
                this.LogInfo("⏰ Timer expired - Back button hidden");
            }
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("SendAndPrintView unloading...");

            try
            {
                SessionManager.TimerTick -= OnSessionTimerTick;
                this.LogInfo("✅ Unsubscribed from timer events");
            }
            catch (Exception ex)
            {
                this.LogError("Error during unload", ex);
            }
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    if (SessionTimerText != null)
                    {
                        SessionTimerText.Text = remainingTime.ToString(@"mm\\:ss");
                    }
                });
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error updating timer: {ex.Message}");
            }
        }

        private void InitializeDefaultPrinter()
        {
            try
            {
                // Get the default print queue
                LocalPrintServer printServer = new LocalPrintServer();
                _defaultPrinter = printServer.DefaultPrintQueue;

                if (_defaultPrinter == null)
                {
                    this.LogWarning("No default printer found");
                    MessageBox.Show("No default printer found. Please set a default printer in Windows settings.",
                        "Printer Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    this.LogInfo($"✅ Default printer: {_defaultPrinter.FullName}");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error initializing printer", ex);
                MessageBox.Show($"Error initializing printer: {ex.Message}",
                    "Printer Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void PrintButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "PrintButton");

            if (_defaultPrinter == null)
            {
                this.LogWarning("Print attempted but no printer available");
                MessageBox.Show("No printer available. Please check your printer settings.",
                    "Printer Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // ✅ STOP THE TIMER - User clicked print, session is complete
                SessionManager.StopSessionTimer();
                this.LogInfo($"🖨️ Print button clicked - printing {_printQuantity} copies");
                this.LogSessionEvent("PrintStarted", $"{_printQuantity} copies to {_defaultPrinter.FullName}");

                // Start printing in background task
                _ = Task.Run(() =>
                {
                    try
                    {
                        Dispatcher.Invoke(() => PrintImageDirectly());
                    }
                    catch (Exception ex)
                    {
                        this.LogError("Print job failed", ex);
                        Dispatcher.Invoke(() =>
                        {
                            //MessageBox.Show($"Print job failed: {ex.Message}",
                            //    "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        });
                    }
                });

                // Navigate immediately without waiting for print to complete
                this.LogInfo("Navigating to QRCodeDownloadView");
                this.NavigationService?.Navigate(new QRCodeDownloadView(_finalImagePath));
            }
            catch (Exception ex)
            {
                this.LogError("Failed to start print", ex);
                //MessageBox.Show($"Failed to start print: {ex.Message}",
                //    "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            e.Handled = true;
        }

        private void PrintImageDirectly()
        {
            if (_defaultPrinter == null || !File.Exists(_finalImagePath)) return;

            this.LogInfo($"🖨️ Starting print job: {_printQuantity} page(s)");

            // Load the image
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(_finalImagePath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            var capabilities = _defaultPrinter.GetPrintCapabilities();

            // Get the actual printable area
            double pageWidth = capabilities.PageImageableArea.ExtentWidth;
            double pageHeight = capabilities.PageImageableArea.ExtentHeight;
            double originX = capabilities.PageImageableArea.OriginWidth;
            double originY = capabilities.PageImageableArea.OriginHeight;

            // Full paper size
            double paperWidth = _defaultPrinter.UserPrintTicket.PageMediaSize.Width.Value;
            double paperHeight = _defaultPrinter.UserPrintTicket.PageMediaSize.Height.Value;

            this.LogInfo($"📏 Paper: {paperWidth:F1}x{paperHeight:F1} WPF units");
            this.LogInfo($"📏 Printable: {pageWidth:F1}x{pageHeight:F1} WPF units");
            this.LogInfo($"📏 Margins: Left={originX:F1}, Top={originY:F1}");
            this.LogInfo($"📏 Image: {bitmap.PixelWidth}x{bitmap.PixelHeight} pixels");

            // Calculate scaling
            //double imageAspectRatio = (double)bitmap.PixelWidth / bitmap.PixelHeight;
            //double pageAspectRatio = pageWidth / pageHeight;

            //double drawWidth, drawHeight;
            //if (imageAspectRatio > pageAspectRatio)
            //{
            //    drawWidth = pageWidth;
            //    drawHeight = pageWidth / imageAspectRatio;
            //}
            //else
            //{
            //    drawHeight = pageHeight;
            //    drawWidth = pageHeight * imageAspectRatio;
            //}

            //// Center the image within the PRINTABLE area
            //double x = originX + (pageWidth - drawWidth) / 2;
            //double y = originY + (pageHeight - drawHeight) / 2;

            //this.LogInfo($"📐 Scaled: {drawWidth:F1}x{drawHeight:F1}");
            //this.LogInfo($"📐 Position: ({x:F1}, {y:F1})");
            // ✅ ADD SAFETY MARGIN: Reduce printable area by 5% to prevent cropping
            double safetyMarginPercent = 0.993; // Use 95% of printable area
            double safePrintWidth = pageWidth * safetyMarginPercent;
            double safePrintHeight = pageHeight * safetyMarginPercent;

            this.LogInfo($"📏 Safe print area (95%): {safePrintWidth:F1}x{safePrintHeight:F1}");

            // Calculate scaling using SAFE print area
            double imageAspectRatio = (double)bitmap.PixelWidth / bitmap.PixelHeight;
            double pageAspectRatio = safePrintWidth / safePrintHeight;

            double drawWidth, drawHeight;
            if (imageAspectRatio > pageAspectRatio)
            {
                drawWidth = safePrintWidth;
                drawHeight = safePrintWidth / imageAspectRatio;
            }
            else
            {
                drawHeight = safePrintHeight;
                drawWidth = safePrintHeight * imageAspectRatio;
            }

            // Center the image within the FULL printable area
            double x = originX + (pageWidth - drawWidth) / 2;
            double y = originY + (pageHeight - drawHeight) / 2;

            this.LogInfo($"📐 Scaled (with 5% safety margin): {drawWidth:F1}x{drawHeight:F1}");
            this.LogInfo($"📐 Position: ({x:F1}, {y:F1})");
            this.LogInfo($"📐 Margins from edges: L/R={(pageWidth - drawWidth) / 2:F1}, T/B={(pageHeight - drawHeight) / 2:F1}");

            try
            {
                var fixedDoc = new System.Windows.Documents.FixedDocument();
                fixedDoc.DocumentPaginator.PageSize = new System.Windows.Size(paperWidth, paperHeight);

                // Add multiple pages (one for each copy)
                for (int i = 0; i < _printQuantity; i++)
                {
                    var fixedPage = new System.Windows.Documents.FixedPage
                    {
                        Width = paperWidth,
                        Height = paperHeight
                    };

                    var image = new System.Windows.Controls.Image
                    {
                        Source = bitmap,
                        Width = drawWidth,
                        Height = drawHeight,
                        Stretch = System.Windows.Media.Stretch.Uniform // ✅ Maintains aspect ratio
                    };

                    System.Windows.Documents.FixedPage.SetLeft(image, x);
                    System.Windows.Documents.FixedPage.SetTop(image, y);

                    fixedPage.Children.Add(image);

                    var pageContent = new System.Windows.Documents.PageContent();
                    pageContent.Child = fixedPage;

                    fixedDoc.Pages.Add(pageContent);

                    this.LogInfo($"  ✅ Added page {i + 1}/{_printQuantity}");
                }

                // Write the entire document at once
                XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(_defaultPrinter);
                writer.Write(fixedDoc);

                this.LogInfo($"🖨️ Print job completed: {_printQuantity} page(s) sent to printer");
                this.LogSessionEvent("PrintCompleted", $"{_printQuantity} copies sent to {_defaultPrinter.FullName}");
            }
            catch (Exception ex)
            {
                this.LogError("Print job failed", ex);
                throw;
            }
        }

        // Alternative Method 2: Print using System.Drawing (if you need more control)
        private void PrintImageUsingSystemDrawing()
        {
            if (_defaultPrinter == null || !File.Exists(_finalImagePath)) return;

            System.Drawing.Printing.PrintDocument printDoc = new System.Drawing.Printing.PrintDocument();

            // Set the printer name
            printDoc.PrinterSettings.PrinterName = _defaultPrinter.FullName;

            // Handle the PrintPage event
            printDoc.PrintPage += (sender, e) =>
            {
                if (e.Graphics == null) return;

                // Load the image using System.Drawing
                using (System.Drawing.Image img = System.Drawing.Image.FromFile(_finalImagePath))
                {
                    // Get the printable area
                    System.Drawing.Rectangle bounds = e.MarginBounds;

                    // Calculate scaling to fit while maintaining aspect ratio
                    float imageAspectRatio = (float)img.Width / img.Height;
                    float pageAspectRatio = (float)bounds.Width / bounds.Height;

                    int drawWidth, drawHeight;
                    if (imageAspectRatio > pageAspectRatio)
                    {
                        // Image is wider
                        drawWidth = bounds.Width;
                        drawHeight = (int)(bounds.Width / imageAspectRatio);
                    }
                    else
                    {
                        // Image is taller
                        drawHeight = bounds.Height;
                        drawWidth = (int)(bounds.Height * imageAspectRatio);
                    }

                    // Center the image
                    int x = bounds.Left + (bounds.Width - drawWidth) / 2;
                    int y = bounds.Top + (bounds.Height - drawHeight) / 2;

                    // Draw the image
                    e.Graphics.DrawImage(img, x, y, drawWidth, drawHeight);
                }
            };

            // Print without showing dialog
            printDoc.Print();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "BackButton");

            // Don't allow going back if timer expired
            if (_isTimerExpired)
            {
                this.LogWarning("Back navigation blocked - timer expired");
                //MessageBox.Show("Session time has expired. Please complete the printing process.",
                //  "Session Expired", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (NavigationService != null && NavigationService.CanGoBack)
            {
                this.LogInfo("Navigating back from SendAndPrintView");
                NavigationService.GoBack();
            }
            else
            {
                this.LogWarning("Cannot navigate back - NavigationService unavailable");
            }

            e.Handled = true;
        }

        // ✅ Touch event handlers for SendAndPrintView buttons
        private void PrintButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "PrintButton");
            PrintButton_Click(sender, e);
            e.Handled = true;
        }

        private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "BackButton");
            BackButton_Click(sender, e);
            e.Handled = true;
        }
    }
}