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
using System.Windows.Input; // ✅ Added for TouchEventArgs
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PhotoboothApp.Views.Payment
{
    public partial class PaymentView : Page
    {
        private DispatcherTimer? _autoNavigateTimer;
        private DispatcherTimer? _paymentStatusTimer; // ✅ NEW: Timer for checking payment status
        private static readonly HttpClient client = new HttpClient();
        private string? _currentOrderId;

        // Data passed from previous page
        private readonly int _numberOfPhotos;
        private readonly string? _voucherCode;

        // Price data that will be received from backend
        private decimal _originalPrice;
        private decimal _discountAmount;
        private decimal _finalPrice;

        // ✅ NEW: Payment status tracking
        private bool _paymentCompleted = false;
        private int _statusCheckAttempts = 0;
        private const int MAX_STATUS_CHECK_ATTEMPTS = 60; // Check for 60 seconds (2 minutes at 2-second intervals)
                                                          // Constructor that accepts the number of photos and optional voucher code
        public PaymentView(int numberOfPhotos, string? voucherCode = null)
        {
            InitializeComponent();
            _numberOfPhotos = numberOfPhotos;
            _voucherCode = voucherCode;

            // ✅ Store voucher code in SessionManager
            SessionManager.VoucherCode = voucherCode;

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

            // ✅ MODIFIED: Start payment status checking instead of auto-navigation
            StartPaymentStatusPolling();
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
            // Building the URL - backend will handle all price calculations
            string backendUrl = "http://localhost:5000/api/payment/qris";

            // Building query parameters - sending quantity and voucher code
            var queryParams = new System.Collections.Generic.List<string>();

            // Sending quantity (backend parameter name)
            queryParams.Add($"quantity={_numberOfPhotos}");

            // Adding voucher code if provided
            if (!string.IsNullOrEmpty(_voucherCode))
            {
                queryParams.Add($"voucherCode={Uri.EscapeDataString(_voucherCode)}");
            }

            // Appending query parameters to URL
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

                // ✅ Store order ID in SessionManager
                SessionManager.OrderId = _currentOrderId;

                // Get price information from backend response
                if (root.TryGetProperty("originalPrice", out var originalPriceElement))
                {
                    _originalPrice = originalPriceElement.GetDecimal();
                    SessionManager.OriginalPrice = _originalPrice; // ✅ Store in SessionManager
                    Console.WriteLine($"💰 Backend Original Price: Rp {_originalPrice:N0}");
                }

                if (root.TryGetProperty("discountAmount", out var discountElement))
                {
                    _discountAmount = discountElement.GetDecimal();
                    SessionManager.DiscountAmount = _discountAmount; // ✅ Store in SessionManager
                    Console.WriteLine($"🎁 Backend Discount Amount: Rp {_discountAmount:N0}");
                }

                if (root.TryGetProperty("finalPrice", out var finalPriceElement))
                {
                    _finalPrice = finalPriceElement.GetDecimal();
                    SessionManager.FinalPrice = _finalPrice; // ✅ Store in SessionManager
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

                // ✅ Hide loading indicator and show QR code
                if (QrLoadingIndicator != null)
                {
                    QrLoadingIndicator.Visibility = Visibility.Collapsed;
                }
                if (QrCodeBox != null)
                {
                    QrCodeBox.Visibility = Visibility.Visible;
                }
                Console.WriteLine("✅ Loading indicator hidden, QR code displayed");

                // Display the price after receiving from backend
                UpdatePriceDisplay();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Error generating QR code: {ex.Message}");

                // ✅ Hide loading indicator on error
                if (QrLoadingIndicator != null)
                {
                    QrLoadingIndicator.Visibility = Visibility.Collapsed;
                }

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

        // ✅ NEW: Start polling for payment status
        private void StartPaymentStatusPolling()
        {
            if (string.IsNullOrEmpty(_currentOrderId))
            {
                Console.WriteLine("❌ Cannot start payment polling: Order ID is null");
                return;
            }

            // Check payment status every 2 seconds
            _paymentStatusTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _paymentStatusTimer.Tick += PaymentStatusTimer_Tick;
            _paymentStatusTimer.Start();

            Console.WriteLine($"\n⏱️ Payment status polling started for Order ID: {_currentOrderId}");
            Console.WriteLine($"   Will check every 2 seconds (max {MAX_STATUS_CHECK_ATTEMPTS} attempts)");
        }

        // ✅ NEW: Check payment status periodically
        private async void PaymentStatusTimer_Tick(object? sender, EventArgs e)
        {
            if (_paymentCompleted)
            {
                _paymentStatusTimer?.Stop();
                return;
            }

            _statusCheckAttempts++;
            Console.WriteLine($"🔍 Checking payment status (attempt {_statusCheckAttempts}/{MAX_STATUS_CHECK_ATTEMPTS})...");

            // Check if we've exceeded max attempts
            if (_statusCheckAttempts >= MAX_STATUS_CHECK_ATTEMPTS)
            {
                _paymentStatusTimer?.Stop();
                Console.WriteLine("⚠️ Maximum payment check attempts reached. Stopping polling.");

                // Optional: Show a message to user
                MessageBox.Show(
                       "Payment verification timeout. Please check your payment status or try again.",
                   "Payment Pending",
                  MessageBoxButton.OK,
                         MessageBoxImage.Information);
                return;
            }

            try
            {
                string statusUrl = $"http://localhost:5000/api/payment/status/{_currentOrderId}";
                var response = await client.GetAsync(statusUrl);

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync();
                    using var jsonDoc = JsonDocument.Parse(responseBody);
                    var root = jsonDoc.RootElement;

                    if (root.TryGetProperty("status", out var statusElement))
                    {
                        string status = statusElement.GetString() ?? "";
                        Console.WriteLine($"   Payment status: {status}");

                        // Check if payment is successful
                        // Midtrans uses "settlement" for successful transactions
                        if (status.Equals("settlement", StringComparison.OrdinalIgnoreCase) ||
                               status.Equals("capture", StringComparison.OrdinalIgnoreCase) ||
                           status.Equals("success", StringComparison.OrdinalIgnoreCase))
                        {
                            _paymentCompleted = true;
                            _paymentStatusTimer?.Stop();

                            Console.WriteLine("✅ Payment successful! Navigating to next page...");

                            // ✅ Navigate directly without showing dialog
                            // Navigate to success page
                            this.NavigationService?.Navigate(new SuccessPayment());
                        }
                        else if (status.Equals("deny", StringComparison.OrdinalIgnoreCase) ||
                         status.Equals("cancel", StringComparison.OrdinalIgnoreCase) ||
                           status.Equals("expire", StringComparison.OrdinalIgnoreCase) ||
                         status.Equals("failure", StringComparison.OrdinalIgnoreCase))
                        {
                            _paymentCompleted = true;
                            _paymentStatusTimer?.Stop();

                            Console.WriteLine($"❌ Payment failed with status: {status}");

                            MessageBox.Show(
                          $"Payment {status}. Please try again.",
                               "Payment Failed",
                               MessageBoxButton.OK,
                                 MessageBoxImage.Warning);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error checking payment status: {ex.Message}");
            }
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _autoNavigateTimer?.Stop();
            _paymentStatusTimer?.Stop(); // ✅ Stop payment status polling
            Console.WriteLine("🛑 Payment status polling stopped - page unloaded");
        }

        // ✅ Back button handler
        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            // Stop timers
            _autoNavigateTimer?.Stop();
            _paymentStatusTimer?.Stop();

            // Navigate back to the previous page
            if (NavigationService != null && NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for back button
        private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            BackButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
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
    }
}
