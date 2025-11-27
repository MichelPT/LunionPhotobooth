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
        private int _printQuantity; // Removed 'readonly' so we can update it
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

            // ✅ SAFETY CHECK: Sync quantity with SessionManager on load
            // This handles cases where navigation might have desynced the value
            if (SessionManager.PrintQuantity > 0)
            {
                _printQuantity = SessionManager.PrintQuantity;
            }

            this.LogSessionEvent("PageLoaded", $"SendAndPrintView - Print: {_printQuantity} copies");

            if (File.Exists(_finalImagePath))
            {
                // Load image with cache options to ensure freshness
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(_finalImagePath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bitmap.EndInit();
                bitmap.Freeze();

                FinalImagePreview.Source = bitmap;
                this.LogInfo($"✅ Loaded final image: {Path.GetFileName(_finalImagePath)}");
            }
            else
            {
                this.LogError($"Image file not found: {_finalImagePath}");
            }

            InitializeDefaultPrinter();

            SessionManager.TimerTick += OnSessionTimerTick;
            OnSessionTimerTick(SessionManager.GetRemainingTime());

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
                        // ✅ Fix: Correct formatting to prevent crash
                        SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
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
                // ✅ 1. SAFETY DELAY: Wait 500ms to ensure variables are stable
                // and to prevent accidental double-clicks from confusing logic
                if (PrintButton != null) PrintButton.IsEnabled = false; // Prevent double click
                await Task.Delay(500);

                // ✅ 2. TRIPLE CHECK QUANTITY
                // Check local var, SessionManager, and ensure min 1
                int actualQtyToPrint = Math.Max(_printQuantity, SessionManager.PrintQuantity);
                if (actualQtyToPrint < 1) actualQtyToPrint = 1;

                this.LogInfo($"🖨️ Print Request Started. Calculated Copies: {actualQtyToPrint}");

                SessionManager.StopSessionTimer();
                this.LogSessionEvent("PrintStarted", $"{actualQtyToPrint} copies to {_defaultPrinter.FullName}");

                // Start printing in background task
                // We pass the explicit 'actualQtyToPrint' variable to ensure thread safety
                await Task.Run(() =>
                {
                    try
                    {
                        // We must invoke printing on the UI thread because it uses Visuals (Images)
                        Dispatcher.Invoke(() => PrintImageDirectly(actualQtyToPrint));
                    }
                    catch (Exception ex)
                    {
                        this.LogError("Print job failed inside Task", ex);
                    }
                });

                // Navigate immediately after sending job
                this.LogInfo("Navigating to QRCodeDownloadView");
                this.NavigationService?.Navigate(new QRCodeDownloadView(_finalImagePath));
            }
            catch (Exception ex)
            {
                this.LogError("Failed to start print process", ex);
                // Re-enable button if it failed
                if (PrintButton != null) PrintButton.IsEnabled = true;
            }

            e.Handled = true;
        }

        // ✅ Updated: Accepts quantity as parameter
        private void PrintImageDirectly(int quantity)
        {
            if (_defaultPrinter == null || !File.Exists(_finalImagePath))
            {
                this.LogError("Cannot print: Printer is null or file missing");
                return;
            }

            this.LogInfo($"🖨️ Building print job for {quantity} page(s)...");

            // Load the image
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(_finalImagePath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            var capabilities = _defaultPrinter.GetPrintCapabilities();

            double paperWidth = _defaultPrinter.UserPrintTicket.PageMediaSize.Width.Value;
            double paperHeight = _defaultPrinter.UserPrintTicket.PageMediaSize.Height.Value;

            // Get printable area
            double pageWidth = capabilities.PageImageableArea.ExtentWidth;
            double pageHeight = capabilities.PageImageableArea.ExtentHeight;
            double originX = capabilities.PageImageableArea.OriginWidth;
            double originY = capabilities.PageImageableArea.OriginHeight;

            // Safety Margin (99.3%)
            double safetyMarginPercent = 0.994;
            double safePrintWidth = pageWidth * safetyMarginPercent;
            double safePrintHeight = pageHeight * safetyMarginPercent;

            // Calculate scaling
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

            double x = originX + (pageWidth - drawWidth) / 2;
            double y = originY + (pageHeight - drawHeight) / 2;

            try
            {
                var fixedDoc = new System.Windows.Documents.FixedDocument();
                fixedDoc.DocumentPaginator.PageSize = new System.Windows.Size(paperWidth, paperHeight);

                // ✅ LOOP: Add exact number of pages based on the passed quantity
                for (int i = 0; i < quantity; i++)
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
                        Stretch = System.Windows.Media.Stretch.Uniform
                    };

                    System.Windows.Documents.FixedPage.SetLeft(image, x);
                    System.Windows.Documents.FixedPage.SetTop(image, y);

                    fixedPage.Children.Add(image);

                    var pageContent = new System.Windows.Documents.PageContent();
                    pageContent.Child = fixedPage;

                    fixedDoc.Pages.Add(pageContent);

                    this.LogInfo($"  ➕ Added page {i + 1} of {quantity} to document");
                }

                // ✅ FORCE UI UPDATE: Ensure document is "ready" before sending to printer driver
                // This helps prevents race conditions where writer sees 0 pages
                System.Windows.Application.Current.Dispatcher.Invoke(
                    System.Windows.Threading.DispatcherPriority.Background,
                    new Action(delegate { })
                );

                XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(_defaultPrinter);

                // Send to printer
                writer.Write(fixedDoc);

                this.LogInfo($"✅ SENT TO PRINTER: Job sent with {quantity} pages.");
                this.LogSessionEvent("PrintCompleted", $"Sent {quantity} copies");
            }
            catch (Exception ex)
            {
                this.LogError("CRITICAL PRINT ERROR", ex);
                throw;
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "BackButton");

            if (_isTimerExpired)
            {
                this.LogWarning("Back navigation blocked - timer expired");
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