using PhotoboothApp.Views.SelectFrame;
using PhotoboothApp.Views.TimerAttention;
using QRCoder;
using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PhotoboothApp.Views.Payment
{
    public partial class PaymentView : Page
    {
   private DispatcherTimer? _autoNavigateTimer;
    private static readonly HttpClient client = new HttpClient();
  private string? _currentOrderId;

     // Data passed from previous page
        private readonly int _numberOfPhotos;
        private readonly string? _voucherCode;
 
        // Price data that will be received from backend
        private decimal _originalPrice;
        private decimal _discountAmount;
   private decimal _finalPrice;

  // Constructor that accepts the number of photos and optional voucher code
    public PaymentView(int numberOfPhotos, string? voucherCode = null)
        {
            InitializeComponent();
            _numberOfPhotos = numberOfPhotos;
        _voucherCode = voucherCode;

            this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;
        
          // Debug log constructor
            Console.WriteLine($"=== PaymentView Constructor ===");
            Console.WriteLine($"Number of Photos: {_numberOfPhotos}");
        Console.WriteLine($"Voucher Code: {(_voucherCode ?? "None")}");
    }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
  Console.WriteLine($"\n=== Page_Loaded Started ===");
         
            // Generate QR code - backend will calculate price and apply discount
         await GenerateAndDisplayQris();

            // Start auto-navigation timer (3 seconds after QR code appears)
 StartAutoNavigation();
      }

   private void UpdatePriceDisplay()
        {
 Console.WriteLine($"\n--- UpdatePriceDisplay ---");
      Console.WriteLine($"Original Price: Rp {_originalPrice:N0}");
            Console.WriteLine($"Discount Amount: Rp {_discountAmount:N0}");
Console.WriteLine($"Final Price: Rp {_finalPrice:N0}");
      
            string formattedFinal = _finalPrice.ToString("N0", new CultureInfo("id-ID"));

            if (_discountAmount > 0)
 {
    // Show discount information
                string formattedOriginal = _originalPrice.ToString("N0", new CultureInfo("id-ID"));
       string formattedDiscount = _discountAmount.ToString("N0", new CultureInfo("id-ID"));

        PriceText.Text = $"{_numberOfPhotos} photos - Rp {formattedFinal}";
Console.WriteLine($"✓ Display text (with discount): {PriceText.Text}");
            }
            else
            {
    // No discount
                PriceText.Text = $"{_numberOfPhotos} photos - Rp {formattedFinal}";
       Console.WriteLine($"✓ Display text (no discount): {PriceText.Text}");
         }

            // Make the price text visible
        PriceText.Visibility = Visibility.Visible;
        }

        private async Task GenerateAndDisplayQris()
        {
            // Build URL - backend will handle all price calculations
            string backendUrl = "http://localhost:5000/api/payment/qris";
  
      // Build query parameters - send quantity and voucher code
            var queryParams = new System.Collections.Generic.List<string>();
     
   // Send quantity (backend parameter name)
    queryParams.Add($"quantity={_numberOfPhotos}");
    
      // Add voucher code if provided
   if (!string.IsNullOrEmpty(_voucherCode))
            {
     queryParams.Add($"voucherCode={Uri.EscapeDataString(_voucherCode)}");
            }
 
     // Append query parameters to URL
        if (queryParams.Count > 0)
   {
     backendUrl += "?" + string.Join("&", queryParams);
       }

            Console.WriteLine($"\n--- GenerateAndDisplayQris ---");
      Console.WriteLine($"🔗 Request URL: {backendUrl}");
 Console.WriteLine($"📸 Number of photos: {_numberOfPhotos}");
            Console.WriteLine($"🎟️ Voucher code: {(_voucherCode ?? "None")}");

         try
     {
   var response = await client.PostAsync(backendUrl, null);
       response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"\n📦 Backend Response:");
  Console.WriteLine(responseBody);
       
          using var jsonDoc = JsonDocument.Parse(responseBody);
var root = jsonDoc.RootElement;

    var qrString = root.GetProperty("qrString").GetString();
      _currentOrderId = root.GetProperty("orderId").GetString();

         // Get price information from backend response
   if (root.TryGetProperty("originalPrice", out var originalPriceElement))
                {
  _originalPrice = originalPriceElement.GetDecimal();
        Console.WriteLine($"💰 Backend Original Price: Rp {_originalPrice:N0}");
         }

      if (root.TryGetProperty("discountAmount", out var discountElement))
       {
           _discountAmount = discountElement.GetDecimal();
           Console.WriteLine($"🎁 Backend Discount Amount: Rp {_discountAmount:N0}");
    }

      if (root.TryGetProperty("finalPrice", out var finalPriceElement))
     {
        _finalPrice = finalPriceElement.GetDecimal();
             Console.WriteLine($"✅ Backend Final Price: Rp {_finalPrice:N0}");
      }

         Console.WriteLine($"\n📊 Price Summary:");
             Console.WriteLine($"   Original: Rp {_originalPrice:N0}");
              Console.WriteLine($"   Discount: Rp {_discountAmount:N0}");
      Console.WriteLine($"   Final: Rp {_finalPrice:N0}");

    // Display QR code
        if (string.IsNullOrEmpty(qrString))
                {
  MessageBox.Show("Failed to get QR code from server.", "Error",
             MessageBoxButton.OK, MessageBoxImage.Error);
   return;
            }

        // Display QR code
       if (qrString.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
     // It's a URL to a QR code image
    QrImage.Source = new BitmapImage(new Uri(qrString));
                }
       else
      {
              // It's a raw QR string, generate the QR code
          QRCodeGenerator qrGenerator = new QRCodeGenerator();
        QRCodeData qrCodeData = qrGenerator.CreateQrCode(qrString, QRCodeGenerator.ECCLevel.Q);
        PngByteQRCode qrCode = new PngByteQRCode(qrCodeData);
         byte[] qrCodeBytes = qrCode.GetGraphic(20);

      QrImage.Source = ConvertBytesToBitmapImage(qrCodeBytes);
     }

         Console.WriteLine($"✓ QR code displayed for Order ID: {_currentOrderId}");

      // Display the price after receiving from backend
     UpdatePriceDisplay();
   }
         catch (Exception ex)
            {
                Console.WriteLine($"✗ Error generating QR code: {ex.Message}");
        MessageBox.Show($"Failed to generate QR code: {ex.Message}", "Error",
       MessageBoxButton.OK, MessageBoxImage.Error);
          }
        }

        private void StartAutoNavigation()
        {
            // Create a timer that fires after 3 seconds
 _autoNavigateTimer = new DispatcherTimer
 {
    Interval = TimeSpan.FromSeconds(3)
         };
        _autoNavigateTimer.Tick += AutoNavigateTimer_Tick;
            _autoNavigateTimer.Start();

            Console.WriteLine("\n⏱️ Auto-navigation timer started. Will navigate to SuccessPayment in 3 seconds...");
        }

        private void AutoNavigateTimer_Tick(object? sender, EventArgs e)
    {
   _autoNavigateTimer?.Stop();
          Console.WriteLine("🚀 Auto-navigating to SuccessPayment...");

            // Navigate to success page
            this.NavigationService?.Navigate(new SuccessPayment());
 }

private BitmapImage ConvertBytesToBitmapImage(byte[] imageData)
        {
       if (imageData == null || imageData.Length == 0) return null!;
      var image = new BitmapImage();
         using (var mem = new MemoryStream(imageData))
   {
          mem.Position = 0;
          image.BeginInit();
        image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
     image.CacheOption = BitmapCacheOption.OnLoad;
    image.UriSource = null;
          image.StreamSource = mem;
  image.EndInit();
            }
    image.Freeze();
     return image;
     }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _autoNavigateTimer?.Stop();
 }
    }
}
