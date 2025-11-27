using PhotoboothApp.Extensions;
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
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PhotoboothApp.Views.Payment
{
    public partial class PaymentView : Page
    {
        private DispatcherTimer? _autoNavigateTimer;
      private DispatcherTimer? _paymentStatusTimer;
        private static readonly HttpClient client = new HttpClient();
        private string? _currentOrderId;

 private readonly int _numberOfPhotos;
   private readonly string? _voucherCode;

        private decimal _originalPrice;
        private decimal _discountAmount;
        private decimal _finalPrice;

    private bool _paymentCompleted = false;
        private int _statusCheckAttempts = 0;
        private const int MAX_STATUS_CHECK_ATTEMPTS = 60;

        public PaymentView(int numberOfPhotos, string? voucherCode = null)
        {
            InitializeComponent();
    _numberOfPhotos = numberOfPhotos;
     _voucherCode = voucherCode;

            SessionManager.VoucherCode = voucherCode;

  this.Loaded += Page_Loaded;
            this.Unloaded += Page_Unloaded;

    this.LogInfo($"PaymentView created - Photos: {_numberOfPhotos}{(_voucherCode != null ? $", Voucher: {_voucherCode}" : "")}");

int storedPrintQuantity = SessionManager.PrintQuantity;
      this.LogInfo($"📄 Print quantity from SessionManager: {storedPrintQuantity}");

   if (_numberOfPhotos != storedPrintQuantity)
      {
      this.LogWarning($"Parameter ({_numberOfPhotos}) doesn't match SessionManager ({storedPrintQuantity})!");
         this.LogInfo($"Using SessionManager value: {storedPrintQuantity}");
            }
   }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
{
         this.LogInfo("💳 PaymentView loading...");
   this.LogSessionEvent("PageLoaded", $"PaymentView - Photos: {_numberOfPhotos}");

            try
            {
           await GenerateAndDisplayQris();
      StartPaymentStatusPolling();
         }
  catch (Exception ex)
      {
                this.LogError("Failed to initialize payment page", ex);
            }
        }

        private void UpdatePriceDisplay()
        {
          this.LogInfo($"💰 Updating price display:");
  this.LogInfo($"   Original: Rp {_originalPrice:N0}");
  this.LogInfo($"   Discount: Rp {_discountAmount:N0}");
        this.LogInfo($"   Final: Rp {_finalPrice:N0}");

            string formattedFinal = _finalPrice.ToString("N0", new CultureInfo("id-ID"));

            if (_discountAmount > 0)
   {
     string formattedOriginal = _originalPrice.ToString("N0", new CultureInfo("id-ID"));
      string formattedDiscount = _discountAmount.ToString("N0", new CultureInfo("id-ID"));

          PriceText.Text = $"{_numberOfPhotos} photos - Rp {formattedFinal}";
 this.LogInfo($"Display (with discount): {PriceText.Text}");
 }
            else
            {
    PriceText.Text = $"{_numberOfPhotos} photos - Rp {formattedFinal}";
           this.LogInfo($"Display (no discount): {PriceText.Text}");
    }

            PriceText.Visibility = Visibility.Visible;
        }

        private async Task GenerateAndDisplayQris()
{
            string backendUrl = "http://localhost:5000/api/payment/qris";

       var queryParams = new System.Collections.Generic.List<string>();
        queryParams.Add($"quantity={_numberOfPhotos}");

  if (!string.IsNullOrEmpty(_voucherCode))
         {
             queryParams.Add($"voucherCode={Uri.EscapeDataString(_voucherCode)}");
 }

      if (queryParams.Count > 0)
            {
      backendUrl += "?" + string.Join("&", queryParams);
      }

      this.LogInfo($"🔗 Generating QR code...");
            this.LogInfo($"   Request URL: {backendUrl}");
   this.LogInfo($" Photos: {_numberOfPhotos}");
            this.LogInfo($"   Voucher: {(_voucherCode ?? "None")}");

         try
            {
     var response = await client.PostAsync(backendUrl, null);
this.LogInfo($"API response status: {response.StatusCode}");

          response.EnsureSuccessStatusCode();

   var responseBody = await response.Content.ReadAsStringAsync();
         this.LogInfo($"📦 Backend response received ({responseBody.Length} characters)");

        using var jsonDoc = JsonDocument.Parse(responseBody);
     var root = jsonDoc.RootElement;

  var qrString = root.GetProperty("qrString").GetString();
                _currentOrderId = root.GetProperty("orderId").GetString();

    SessionManager.OrderId = _currentOrderId;
           this.LogInfo($"✅ Order ID: {_currentOrderId}");

 if (root.TryGetProperty("originalPrice", out var originalPriceElement))
    {
           _originalPrice = originalPriceElement.GetDecimal();
        SessionManager.OriginalPrice = _originalPrice;
        this.LogInfo($"💰 Original Price: Rp {_originalPrice:N0}");
                }

                if (root.TryGetProperty("discountAmount", out var discountElement))
    {
             _discountAmount = discountElement.GetDecimal();
     SessionManager.DiscountAmount = _discountAmount;
        this.LogInfo($"🎁 Discount: Rp {_discountAmount:N0}");
   }

           if (root.TryGetProperty("finalPrice", out var finalPriceElement))
            {
    _finalPrice = finalPriceElement.GetDecimal();
         SessionManager.FinalPrice = _finalPrice;
   this.LogInfo($"✅ Final Price: Rp {_finalPrice:N0}");
    }

        this.LogSessionEvent("QRCodeGenerated", $"OrderId: {_currentOrderId}, Amount: Rp {_finalPrice:N0}");

     if (string.IsNullOrEmpty(qrString))
                {
        this.LogError("QR code string is empty");
  MessageBox.Show("Failed to get QR code from server.", "Error",
    MessageBoxButton.OK, MessageBoxImage.Error);
     return;
     }

   if (qrString.StartsWith("http", StringComparison.OrdinalIgnoreCase))
         {
        QrImage.Source = new BitmapImage(new Uri(qrString));
        this.LogInfo("QR code displayed from URL");
}
 else
        {
 QRCodeGenerator qrGenerator = new QRCodeGenerator();
         QRCodeData qrCodeData = qrGenerator.CreateQrCode(qrString, QRCodeGenerator.ECCLevel.Q);
       PngByteQRCode qrCode = new PngByteQRCode(qrCodeData);
     byte[] qrCodeBytes = qrCode.GetGraphic(20);

     QrImage.Source = ConvertBytesToBitmapImage(qrCodeBytes);
this.LogInfo("QR code generated and displayed");
                }

        if (QrLoadingIndicator != null)
     {
       QrLoadingIndicator.Visibility = Visibility.Collapsed;
  }
    if (QrCodeBox != null)
                {
      QrCodeBox.Visibility = Visibility.Visible;
    }
this.LogInfo("✅ QR code displayed successfully");

      UpdatePriceDisplay();
 }
         catch (HttpRequestException ex)
            {
        this.LogError("Network error generating QR code", ex);

   if (QrLoadingIndicator != null)
          {
       QrLoadingIndicator.Visibility = Visibility.Collapsed;
                }

          MessageBox.Show($"Failed to generate QR code: {ex.Message}", "Error",
          MessageBoxButton.OK, MessageBoxImage.Error);
            }
   catch (Exception ex)
    {
  this.LogError("Unexpected error generating QR code", ex);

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
        _autoNavigateTimer = new DispatcherTimer
  {
  Interval = TimeSpan.FromSeconds(3)
 };
            _autoNavigateTimer.Tick += AutoNavigateTimer_Tick;
 _autoNavigateTimer.Start();

   this.LogInfo("⏱️ Auto-navigation timer started (3 seconds)");
   }

        private void AutoNavigateTimer_Tick(object? sender, EventArgs e)
     {
          _autoNavigateTimer?.Stop();
            this.LogInfo("🚀 Auto-navigating to SuccessPayment");

    try
        {
                this.NavigationService?.Navigate(new SuccessPayment());
    }
   catch (Exception ex)
        {
        this.LogError("Failed to auto-navigate to SuccessPayment", ex);
            }
        }

        private void StartPaymentStatusPolling()
   {
            if (string.IsNullOrEmpty(_currentOrderId))
   {
       this.LogError("Cannot start payment polling: Order ID is null");
        return;
   }

   _paymentStatusTimer = new DispatcherTimer
            {
             Interval = TimeSpan.FromSeconds(2)
            };
            _paymentStatusTimer.Tick += PaymentStatusTimer_Tick;
     _paymentStatusTimer.Start();

       this.LogInfo($"⏱️ Payment status polling started");
    this.LogInfo($"   Order ID: {_currentOrderId}");
      this.LogInfo($"   Interval: 2 seconds");
        this.LogInfo($"   Max attempts: {MAX_STATUS_CHECK_ATTEMPTS}");
      }


        private async void PaymentStatusTimer_Tick(object? sender, EventArgs e)
        {
            if (_paymentCompleted)
            {
                _paymentStatusTimer?.Stop();
                return;
            }

            _statusCheckAttempts++;
            this.LogInfo($"🔍 Checking payment status (attempt {_statusCheckAttempts}/{MAX_STATUS_CHECK_ATTEMPTS})");

            if (_statusCheckAttempts >= MAX_STATUS_CHECK_ATTEMPTS)
            {
                _paymentStatusTimer?.Stop();
                this.LogWarning($"⚠️ Maximum payment check attempts reached ({MAX_STATUS_CHECK_ATTEMPTS})");
                this.LogSessionEvent("PaymentTimeout", $"OrderId: {_currentOrderId}");

                MessageBox.Show(
                    "Payment verification timeout. Please check your payment status or try again.",
                    "Payment Pending",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                this.LogInfo("✅ Navigating back");
                NavigationService.GoBack();

                return;
            }

            try
            {
                string statusUrl = $"http://localhost:5000/api/payment/status/{_currentOrderId}";
                this.LogInfo($"   Requesting: {statusUrl}");

                var response = await client.GetAsync(statusUrl);
                var responseBody = await response.Content.ReadAsStringAsync();

                this.LogInfo($"   Response Status: {response.StatusCode}");
                this.LogInfo($"   Response Body: {responseBody}");

                if (response.IsSuccessStatusCode)
                {
                    using var jsonDoc = JsonDocument.Parse(responseBody);
                    var root = jsonDoc.RootElement;

                    // Log the entire response for debugging
                    this.LogInfo($"   Full JSON Response: {root.ToString()}");

                    if (root.TryGetProperty("status", out var statusElement))
                    {
                        string status = statusElement.GetString() ?? "";
                        this.LogInfo($"   ✅ Payment status: {status}");

                        // Also check for isPaid boolean if your enhanced endpoint returns it
                        bool isPaid = false;
                        if (root.TryGetProperty("isPaid", out var isPaidElement))
                        {
                            isPaid = isPaidElement.GetBoolean();
                            this.LogInfo($"   ✅ isPaid flag: {isPaid}");
                        }

                        // SUCCESS CASES
                        if (status.Equals("settlement", StringComparison.OrdinalIgnoreCase) ||
                            status.Equals("capture", StringComparison.OrdinalIgnoreCase) ||
                            status.Equals("success", StringComparison.OrdinalIgnoreCase) ||
                            isPaid) // Also check the isPaid flag
                        {
                            _paymentCompleted = true;
                            _paymentStatusTimer?.Stop();

                            this.LogInfo("✅ PAYMENT SUCCESSFUL!");
                            this.LogInfo($"   Order ID: {_currentOrderId}");
                            this.LogInfo($"   Final Amount: Rp {_finalPrice:N0}");
                            this.LogInfo($"   Status: {status}");

                            this.LogSessionEvent("PaymentCompleted", $"OrderId: {_currentOrderId}, Amount: Rp {_finalPrice:N0}, Status: {status}");

                            int printQuantity = SessionManager.PrintQuantity;
                            this.LogInfo($"📄 Print quantity confirmed: {printQuantity} copies");

                            // Small delay to ensure UI updates
                            await Task.Delay(500);

                            try
                            {
                                this.LogInfo("🚀 Navigating to SuccessPayment page");
                                this.NavigationService?.Navigate(new SuccessPayment());
                            }
                            catch (Exception navEx)
                            {
                                this.LogError("Failed to navigate to SuccessPayment", navEx);
                            }
                        }
                        // PENDING - Continue polling
                        else if (status.Equals("pending", StringComparison.OrdinalIgnoreCase))
                        {
                            this.LogInfo($"   ⏳ Payment still pending, will check again in 2 seconds");
                        }
                        // FAILURE CASES
                        else if (status.Equals("deny", StringComparison.OrdinalIgnoreCase) ||
                                 status.Equals("cancel", StringComparison.OrdinalIgnoreCase) ||
                                 status.Equals("expire", StringComparison.OrdinalIgnoreCase) ||
                                 status.Equals("failure", StringComparison.OrdinalIgnoreCase))
                        {
                            _paymentCompleted = true;
                            _paymentStatusTimer?.Stop();

                            this.LogWarning($"❌ Payment failed with status: {status}");
                            this.LogSessionEvent("PaymentFailed", $"OrderId: {_currentOrderId}, Status: {status}");

                            MessageBox.Show(
                                $"Payment {status}. Please try again.",
                                "Payment Failed",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                        }
                        else
                        {
                            // Unknown status - log and continue polling
                            this.LogWarning($"⚠️ Unknown payment status: {status}, continuing to poll");
                        }
                    }
                    else
                    {
                        this.LogError("❌ Response does not contain 'status' property");
                    }
                }
                else
                {
                    this.LogWarning($"❌ Payment status check failed: {response.StatusCode}");
                    this.LogWarning($"   Response: {responseBody}");
                }
            }
            catch (HttpRequestException ex)
            {
                this.LogWarning($"⚠️ Network error checking payment status: {ex.Message}");
                // Continue polling on network errors
            }
            catch (JsonException ex)
            {
                this.LogError($"❌ JSON parsing error: {ex.Message}", ex);
                // Continue polling on JSON errors
            }
            catch (Exception ex)
            {
                this.LogError("❌ Unexpected error checking payment status", ex);
                // Continue polling on unexpected errors
            }
        }

        // OPTIONAL: Add a manual refresh button to the XAML
        // Add this method to allow manual status check
        private async void RefreshPaymentStatus_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "RefreshPaymentStatus");
            this.LogInfo("🔄 Manual payment status refresh triggered");

            if (string.IsNullOrEmpty(_currentOrderId))
            {
                this.LogError("Cannot refresh: Order ID is null");
                return;
            }

            try
            {
                string statusUrl = $"http://localhost:5000/api/payment/status/{_currentOrderId}";
                var response = await client.GetAsync(statusUrl);
                var responseBody = await response.Content.ReadAsStringAsync();

                this.LogInfo($"Manual check response: {responseBody}");

                if (response.IsSuccessStatusCode)
                {
                    using var jsonDoc = JsonDocument.Parse(responseBody);
                    var root = jsonDoc.RootElement;

                    if (root.TryGetProperty("status", out var statusElement))
                    {
                        string status = statusElement.GetString() ?? "";

                        if (status.Equals("settlement", StringComparison.OrdinalIgnoreCase))
                        {
                            _paymentCompleted = true;
                            _paymentStatusTimer?.Stop();

                            this.LogInfo("✅ Manual check: Payment is completed!");
                            await Task.Delay(500);
                            this.NavigationService?.Navigate(new SuccessPayment());
                        }
                        else
                        {
                            MessageBox.Show($"Current payment status: {status}", "Payment Status",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error during manual status refresh", ex);
                MessageBox.Show("Failed to check payment status. Please try again.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("PaymentView unloading...");

  try
            {
            _autoNavigateTimer?.Stop();
       _paymentStatusTimer?.Stop();
      this.LogInfo("✅ Payment timers stopped");
       }
    catch (Exception ex)
     {
    this.LogError("Error during page unload", ex);
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
      {
     this.LogUserAction("ButtonClicked", "BackButton");
   this.LogInfo("User navigating back from payment");

      try
        {
       _autoNavigateTimer?.Stop();
     _paymentStatusTimer?.Stop();

            if (NavigationService != null && NavigationService.CanGoBack)
                {
         this.LogInfo("✅ Navigating back");
   NavigationService.GoBack();
                }
    else
     {
       this.LogWarning("Cannot navigate back - NavigationService unavailable");
         }
       }
            catch (Exception ex)
            {
    this.LogError("Failed to navigate back", ex);
}

   e.Handled = true;
        }

        private void BackButton_TouchDown(object sender, TouchEventArgs e)
    {
            this.LogUserAction("ButtonTouched", "BackButton");
            e.Handled = true;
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
