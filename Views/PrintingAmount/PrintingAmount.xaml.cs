using PhotoboothApp.Views.Payment;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace PhotoboothApp.Views.PrintingAmount
{
    // Models for API response
    public class PricingResponse
    {
        [JsonPropertyName("basePrice")]
        public decimal BasePrice { get; set; }

        [JsonPropertyName("additionalPrintPrice")]
        public decimal AdditionalPrintPrice { get; set; }

        [JsonPropertyName("originalPrice")]
        public decimal OriginalPrice { get; set; }

        [JsonPropertyName("discountAmount")]
        public decimal DiscountAmount { get; set; }

        [JsonPropertyName("finalPrice")]
        public decimal FinalPrice { get; set; }

        [JsonPropertyName("discountInfo")]
        public string? DiscountInfo { get; set; }

        [JsonPropertyName("quantity")]
        public int Quantity { get; set; }

        // ✅ NEW: Original voucher values from backend
        [JsonPropertyName("voucherDiscountValue")]
        public decimal? VoucherDiscountValue { get; set; }

        [JsonPropertyName("voucherDiscountType")]
        public string? VoucherDiscountType { get; set; }
    }

    /// <summary>
    /// Interaction logic for PrintingAmount.xaml
    /// </summary>
    public partial class PrintingAmount : Page
    {
        // Variable to hold the current number of prints
        private int _printAmount = 1;
        private const int MAX_PRINTS = 10;
        private const int MIN_PRINTS = 1;
        private string? _voucherCode;

        // Pricing data fetched once from API
        private decimal _basePrice = 35000m; // Default fallback
        private decimal _additionalPrintPrice = 15000m; // Default fallback

        // ✅ FIXED: Store ORIGINAL voucher values, not adjusted amounts
        private decimal _voucherDiscountValue = 0m; // Original voucher value (e.g., 44999)
        private string? _voucherDiscountType = null; // "percentage" or "fixed"
        private string? _discountInfo = null;

        private bool _pricingLoaded = false;

        private static readonly HttpClient _httpClient = new HttpClient();
        private const string API_BASE_URL = "http://localhost:5000/api/payment";

        public PrintingAmount(string? voucherCode = null)
        {
            InitializeComponent();
            _voucherCode = voucherCode;

            // Disable Next button until pricing is loaded
            if (NextButton != null)
            {
                NextButton.IsEnabled = false;
                NextButton.Opacity = 0.5;
            }

            // Load pricing from API once
            _ = LoadInitialPricingAsync();
        }

        private void PlusButton_Click(object sender, RoutedEventArgs e)
        {
            if (_printAmount < MAX_PRINTS)
            {
                _printAmount++;
                UpdateDisplayWithLocalCalculation();
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Plus button
        private void PlusButton_TouchDown(object sender, TouchEventArgs e)
        {
            PlusButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        private void MinusButton_Click(object sender, RoutedEventArgs e)
        {
            if (_printAmount > MIN_PRINTS)
            {
                _printAmount--;
                UpdateDisplayWithLocalCalculation();
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Minus button
        private void MinusButton_TouchDown(object sender, TouchEventArgs e)
        {
            MinusButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Calculate final price based on current quantity
                decimal finalPrice = CalculateFinalPrice();

                // ✅ Store print quantity in SessionManager
                SessionManager.PrintQuantity = _printAmount;
                Console.WriteLine($"📄 Stored print quantity in session: {_printAmount}");

                // ✅ Disable button to prevent double-click
                NextButton.IsEnabled = false;
                NextButton.Opacity = 0.5;

                Console.WriteLine($"🚀 Navigating to payment: Quantity={_printAmount}, FinalPrice={finalPrice}");

                // Navigate to PaymentView with quantity and final price
                if (_voucherCode != null)
                {
                    this.NavigationService?.Navigate(new PaymentView(_printAmount, _voucherCode));
                }
                else
                {
                    this.NavigationService?.Navigate(new PaymentView(_printAmount));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error navigating to payment: {ex.Message}");
                MessageBox.Show($"Error navigating to payment page: {ex.Message}",
              "Navigation Error",
               MessageBoxButton.OK,
                MessageBoxImage.Error);

                // Re-enable button on error
                NextButton.IsEnabled = true;
                NextButton.Opacity = 1.0;
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Next button
        private void NextButton_TouchDown(object sender, TouchEventArgs e)
        {
            NextButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        // ✅ Back button handler
        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate back to the previous page
            if (NavigationService != null && NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Back button
        private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            BackButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        /// <summary>
        /// Fetches pricing information from the backend API ONCE on page load
        /// </summary>
        private async Task LoadInitialPricingAsync()
        {
            try
            {
                // Build API URL with query parameters for initial quantity (1)
                var queryParams = new List<string>
                {
                    $"quantity=1" // Always fetch for quantity 1 to get base pricing
                };

                if (!string.IsNullOrEmpty(_voucherCode))
                {
                    queryParams.Add($"voucherCode={Uri.EscapeDataString(_voucherCode)}");
                }

                string apiUrl = $"{API_BASE_URL}/qris?{string.Join("&", queryParams)}";

                Console.WriteLine($"🔄 Fetching initial pricing from API: {apiUrl}");

                // Make API request
                var response = await _httpClient.PostAsync(apiUrl, null);

                if (response.IsSuccessStatusCode)
                {
                    var responseContent = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"📦 API Response: {responseContent}");

                    var pricingData = JsonSerializer.Deserialize<PricingResponse>(responseContent,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (pricingData != null)
                    {
                        // Store pricing configuration from API
                        _basePrice = pricingData.BasePrice;
                        _additionalPrintPrice = pricingData.AdditionalPrintPrice;
                        _discountInfo = pricingData.DiscountInfo;

                        // ✅ FIXED: Use ORIGINAL voucher values from backend
                        if (pricingData.VoucherDiscountValue.HasValue && pricingData.VoucherDiscountValue.Value > 0)
                        {
                            _voucherDiscountValue = pricingData.VoucherDiscountValue.Value;
                            _voucherDiscountType = pricingData.VoucherDiscountType;

                            Console.WriteLine($"✅ Voucher loaded from API:");
                            Console.WriteLine($"   Type: {_voucherDiscountType}");
                            Console.WriteLine($"   Value: {_voucherDiscountValue:N0}");
                            Console.WriteLine($"   Info: {_discountInfo}");
                        }
                        else
                        {
                            Console.WriteLine("✓ No voucher discount");
                        }

                        _pricingLoaded = true;

                        Console.WriteLine($"✅ Pricing loaded successfully:");
                        Console.WriteLine($"   Base Price: Rp {_basePrice:N0}");
                        Console.WriteLine($"   Additional Print Price: Rp {_additionalPrintPrice:N0}");

                        // Update UI with calculated prices
                        UpdateDisplayWithLocalCalculation();

                        // Enable Next button now that pricing is loaded
                        if (NextButton != null)
                        {
                            NextButton.IsEnabled = true;
                            NextButton.Opacity = 1.0;
                            Console.WriteLine("✅ Next button enabled - pricing loaded");
                        }
                        return;
                    }
                }
                else
                {
                    Console.WriteLine($"⚠️ API request failed: {response.StatusCode}");
                    var errorContent = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Error response: {errorContent}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error fetching pricing from API: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
            }

            // Fallback: Use default values if API fails
            Console.WriteLine($"⚠️ Using fallback pricing configuration");
            _pricingLoaded = true;
            UpdateDisplayWithLocalCalculation();

            // Enable Next button even with fallback pricing
            if (NextButton != null)
            {
                NextButton.IsEnabled = true;
                NextButton.Opacity = 1.0;
                Console.WriteLine("✅ Next button enabled - using fallback pricing");
            }
        }

        /// <summary>
        /// Calculates the final price based on current quantity and cached pricing
        /// </summary>
        private decimal CalculateFinalPrice()
        {
            // Calculate base price for quantity
            decimal originalPrice;
            if (_printAmount == 1)
            {
                originalPrice = _basePrice;
            }
            else
            {
                originalPrice = _basePrice + ((_printAmount - 1) * _additionalPrintPrice);
            }

            // Apply discount if applicable
            decimal discountAmount = 0;
            if (!string.IsNullOrEmpty(_voucherCode) && _voucherDiscountValue > 0)
            {
                if (_voucherDiscountType == "percentage")
                {
                    // ✅ Apply percentage to current quantity's original price
                    discountAmount = (originalPrice * _voucherDiscountValue) / 100;
                }
                else if (_voucherDiscountType == "fixed")
                {
                    // ✅ FIXED: Use original voucher value, then cap at price - 1
                    discountAmount = Math.Min(_voucherDiscountValue, originalPrice - 1);
                }
            }

            decimal finalPrice = originalPrice - discountAmount;

            // Ensure price doesn't go below 1
            if (finalPrice < 1) finalPrice = 1;

            Console.WriteLine($"🧮 Price calculation for quantity {_printAmount}:");
            Console.WriteLine($"   Original: Rp {originalPrice:N0}");
            Console.WriteLine($"   Voucher value: Rp {_voucherDiscountValue:N0}");
            Console.WriteLine($"   Discount applied: Rp {discountAmount:N0}");
            Console.WriteLine($"   Final: Rp {finalPrice:N0}");

            return finalPrice;
        }

        /// <summary>
        /// Updates the UI display with locally calculated prices (no API call)
        /// </summary>
        private void UpdateDisplayWithLocalCalculation()
        {
            try
            {
                // Update quantity display
                AmountText.Text = _printAmount.ToString();

                if (!_pricingLoaded)
                {
                    // Show loading, hide price display
                    LoadingPanel.Visibility = Visibility.Visible;
                    PriceDisplayPanel.Visibility = Visibility.Collapsed;
                    return;
                }

                // Hide loading, show price display once loaded
                LoadingPanel.Visibility = Visibility.Collapsed;
                PriceDisplayPanel.Visibility = Visibility.Visible;

                // Calculate prices locally using the same logic as CalculateFinalPrice
                decimal originalPrice;
                if (_printAmount == 1)
                {
                    originalPrice = _basePrice;
                }
                else
                {
                    originalPrice = _basePrice + ((_printAmount - 1) * _additionalPrintPrice);
                }

                decimal discountAmount = 0;
                decimal finalPrice = originalPrice;

                // Apply discount if voucher exists
                if (!string.IsNullOrEmpty(_voucherCode) && _voucherDiscountValue > 0)
                {
                    if (_voucherDiscountType == "percentage")
                    {
                        discountAmount = (originalPrice * _voucherDiscountValue) / 100;
                    }
                    else if (_voucherDiscountType == "fixed")
                    {
                        // ✅ FIXED: Use original voucher value, cap at price - 1
                        discountAmount = Math.Min(_voucherDiscountValue, originalPrice - 1);
                    }

                    finalPrice = originalPrice - discountAmount;
                    if (finalPrice < 1) finalPrice = 1;
                }

                // Format prices in Indonesian Rupiah
                var idCulture = new CultureInfo("id-ID");
                string formattedOriginal = originalPrice.ToString("N0", idCulture);
                string formattedFinal = finalPrice.ToString("N0", idCulture);
                string formattedDiscount = discountAmount.ToString("N0", idCulture);

                // Update price display
                FinalPriceText.Text = $"Rp {formattedFinal}";

                // Show/hide original price (strikethrough) if discount applied
                bool hasDiscount = discountAmount > 0 && !string.IsNullOrEmpty(_voucherCode);

                if (hasDiscount)
                {
                    // Show original price with strikethrough before final price
                    OriginalPriceText.Text = $"Rp {formattedOriginal}";
                    OriginalPriceText.Visibility = Visibility.Visible;

                    Console.WriteLine($"💰 Display - Qty={_printAmount}, Original=Rp {formattedOriginal}, Discount=Rp {formattedDiscount}, Final=Rp {formattedFinal}");
                }
                else
                {
                    // Hide original price if no discount
                    OriginalPriceText.Visibility = Visibility.Collapsed;

                    Console.WriteLine($"💰 Display - Qty={_printAmount}, Price=Rp {formattedFinal}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error updating price display: {ex.Message}");
            }
        }
    }
}
