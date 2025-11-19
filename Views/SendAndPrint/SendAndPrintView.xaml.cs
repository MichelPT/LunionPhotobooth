using PhotoboothApp.Views.QRCodeDownload;
using System;
using System.IO;
using System.Printing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input; // ✅ Added for TouchEventArgs
using System.Windows.Media.Imaging;
using System.Windows.Xps;

namespace PhotoboothApp.Views.SendAndPrint
{
    public partial class SendAndPrintView : Page
    {
        private readonly string _finalImagePath;
        private readonly int _printQuantity;
        private PrintQueue? _defaultPrinter;
        private readonly bool _isTimerExpired; // ✅ NEW: Track if timer expired

        public SendAndPrintView(string finalImagePath, int printQuantity = 1)
        {
            InitializeComponent();
            _finalImagePath = finalImagePath;
            _printQuantity = printQuantity;
            _isTimerExpired = SessionManager.IsTimerExpired; // ✅ NEW: Check timer status
            this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;

            Console.WriteLine($"📄 SendAndPrintView initialized with {_printQuantity} copies to print");
            Console.WriteLine($"⏰ Timer expired: {_isTimerExpired}");
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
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
                Console.WriteLine($"✅ Loaded final image: {Path.GetFileName(_finalImagePath)}");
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
   Console.WriteLine("⏰ Timer expired - Back button hidden");
            }
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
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

        private void InitializeDefaultPrinter()
        {
            try
            {
                // Get the default print queue
                LocalPrintServer printServer = new LocalPrintServer();
                _defaultPrinter = printServer.DefaultPrintQueue;

                if (_defaultPrinter == null)
                {
                    MessageBox.Show("No default printer found. Please set a default printer in Windows settings.",
                        "Printer Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error initializing printer: {ex.Message}",
                    "Printer Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void PrintButton_Click(object sender, RoutedEventArgs e)
        {
            if (_defaultPrinter == null)
            {
                MessageBox.Show("No printer available. Please check your printer settings.",
                    "Printer Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // ✅ STOP THE TIMER - User clicked print, session is complete
                SessionManager.StopSessionTimer();
                Console.WriteLine($"🖨️ Print button clicked - printing {_printQuantity} copies - timer stopped");

                // Start printing in background task
                _ = Task.Run(() =>
                {
                    try
                    {
                        Dispatcher.Invoke(() => PrintImageDirectly());
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            MessageBox.Show($"Print job failed: {ex.Message}",
                                "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        });
                    }
                });

                // Navigate immediately without waiting for print to complete
                this.NavigationService?.Navigate(new QRCodeDownloadView(_finalImagePath));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to start print: {ex.Message}",
                    "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            
            e.Handled = true; // ✅ Prevent event bubbling
        }

        private void PrintImageDirectly()
        {
            if (_defaultPrinter == null || !File.Exists(_finalImagePath)) return;

            Console.WriteLine($"🖨️ Starting print job: {_printQuantity} copies of {Path.GetFileName(_finalImagePath)}");

            // Load the image
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(_finalImagePath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            // Create a DrawingVisual to hold the image
            System.Windows.Media.DrawingVisual visual = new System.Windows.Media.DrawingVisual();
            using (System.Windows.Media.DrawingContext context = visual.RenderOpen())
            {
                // Get printer's printable area
                double pageWidth = _defaultPrinter.UserPrintTicket.PageMediaSize.Width.Value;
                double pageHeight = _defaultPrinter.UserPrintTicket.PageMediaSize.Height.Value;

                // Calculate scaling to fit the page while maintaining aspect ratio
                double imageAspectRatio = (double)bitmap.PixelWidth / bitmap.PixelHeight;
                double pageAspectRatio = pageWidth / pageHeight;

                double drawWidth, drawHeight;
                if (imageAspectRatio > pageAspectRatio)
                {
                    // Image is wider - fit to width
                    drawWidth = pageWidth;
                    drawHeight = pageWidth / imageAspectRatio;
                }
                else
                {
                    // Image is taller - fit to height
                    drawHeight = pageHeight;
                    drawWidth = pageHeight * imageAspectRatio;
                }

                // Center the image on the page
                double x = (pageWidth - drawWidth) / 2;
                double y = (pageHeight - drawHeight) / 2;

                context.DrawImage(bitmap, new Rect(x, y, drawWidth, drawHeight));
            }

            // Print the specified number of copies
            XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(_defaultPrinter);
            
            for (int i = 0; i < _printQuantity; i++)
            {
                try
                {
                    writer.Write(visual);
                    Console.WriteLine($"  ✅ Printed copy {i + 1}/{_printQuantity}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ❌ Failed to print copy {i + 1}/{_printQuantity}: {ex.Message}");
                }
            }
           
           Console.WriteLine($"🖨️ Print job completed: {_printQuantity} copies sent to printer");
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
            // ✅ Don't allow going back if timer expired
            if (_isTimerExpired)
   {
     Console.WriteLine("⏰ Back navigation blocked - timer expired");
  MessageBox.Show("Session time has expired. Please complete the printing process.",
    "Session Expired", MessageBoxButton.OK, MessageBoxImage.Information);
        return;
   }
      
   // Navigate back to the previous page
    if (NavigationService != null && NavigationService.CanGoBack)
     {
    NavigationService.GoBack();
      }
            
            e.Handled = true; // ✅ Prevent event bubbling
    }

     // ✅ Touch event handlers for SendAndPrintView buttons
   private void PrintButton_TouchDown(object sender, TouchEventArgs e)
        {
            PrintButton_Click(sender, e); // Reuse click logic
       e.Handled = true; // Prevent double-firing
   }

     private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            BackButton_Click(sender, e); // Reuse click logic
         e.Handled = true; // Prevent double-firing
        }
    }
}