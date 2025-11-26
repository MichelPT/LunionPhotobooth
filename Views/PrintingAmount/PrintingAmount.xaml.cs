using PhotoboothApp.Extensions;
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
        private int _printAmount = 1;
  private const int MAX_PRINTS = 10;
        private const int MIN_PRINTS = 1;
        private string? _voucherCode;

        private decimal _basePrice = 35000m;
        private decimal _additionalPrintPrice = 15000m;
  private decimal _voucherDiscountValue = 0m;
        private string? _voucherDiscountType = null;
        private string? _discountInfo = null;
        private bool _pricingLoaded = false;

        private static readonly HttpClient _httpClient = new HttpClient();
        private const string API_BASE_URL = "http://localhost:5000/api/payment";

        public PrintingAmount(string? voucherCode = null)
        {
 InitializeComponent();
            _voucherCode = voucherCode;
this.Loaded += PrintingAmount_Loaded;

          this.LogInfo($"PrintingAmount created{(voucherCode != null ? $" with voucher: {voucherCode}" : " without voucher")}");

            // Disable Next button until pricing is loaded
            if (NextButton != null)
            {
    NextButton.IsEnabled = false;
     NextButton.Opacity = 0.5;
                this.LogInfo("Next button disabled until pricing loads");
         }

    _ = LoadInitialPricingAsync();
        }

        private void PrintingAmount_Loaded(object sender, RoutedEventArgs e)
        {
        this.LogInfo("📄 PrintingAmount page loading...");
    this.LogSessionEvent("PageLoaded", $"PrintingAmount{(_voucherCode != null ? " (with voucher)" : "")}");
        }

        private void PlusButton_Click(object sender, RoutedEventArgs e)
     {
if (_printAmount < MAX_PRINTS)
  {
         _printAmount++;
 this.LogUserAction("QuantityIncreased", $"New quantity: {_printAmount}");
        this.LogInfo($"Print quantity increased to {_printAmount}");
    UpdateDisplayWithLocalCalculation();
    }
       else
        {
          this.LogInfo($"Cannot increase quantity - already at maximum ({MAX_PRINTS})");
 }

     e.Handled = true;
        }

        private void PlusButton_TouchDown(object sender, TouchEventArgs e)
      {
      this.LogUserAction("ButtonTouched", "PlusButton");
   e.Handled = true;
        }

      private void MinusButton_Click(object sender, RoutedEventArgs e)
   {
       if (_printAmount > MIN_PRINTS)
            {
        _printAmount--;
       this.LogUserAction("QuantityDecreased", $"New quantity: {_printAmount}");
                this.LogInfo($"Print quantity decreased to {_printAmount}");
    UpdateDisplayWithLocalCalculation();
    }
            else
      {
                this.LogInfo($"Cannot decrease quantity - already at minimum ({MIN_PRINTS})");
            }

          e.Handled = true;
        }

     private void MinusButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "MinusButton");
            e.Handled = true;
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
    {
     this.LogUserAction("ButtonClicked", "NextButton");
            this.LogInfo($"User proceeding to payment - Quantity: {_printAmount}");

        try
            {
        decimal finalPrice = CalculateFinalPrice();

        // Store print quantity in SessionManager
   SessionManager.PrintQuantity = _printAmount;
          this.LogInfo($"📄 Stored print quantity in SessionManager: {_printAmount}");
    
                // Verify
          int storedValue = SessionManager.PrintQuantity;
       this.LogInfo($"📄 Verification: SessionManager.PrintQuantity = {storedValue}");
   
       if (storedValue != _printAmount)
   {
                    this.LogWarning($"Print quantity mismatch! Expected {_printAmount}, got {storedValue}");
       }

    // Disable button to prevent double-click
      NextButton.IsEnabled = false;
   NextButton.Opacity = 0.5;
     this.LogInfo("Next button disabled to prevent double-click");

         this.LogSessionEvent("ProceedingToPayment", $"Quantity: {_printAmount}, FinalPrice: Rp {finalPrice:N0}");
             this.LogInfo($"🚀 Navigating to payment: Quantity={_printAmount}, FinalPrice=Rp {finalPrice:N0}");

  // Navigate to PaymentView
            try
    {
          if (_voucherCode != null)
           {
             this.LogInfo($"Navigating to PaymentView with voucher: {_voucherCode}");
    this.NavigationService?.Navigate(new PaymentView(_printAmount, _voucherCode));
         }
      else
   {
               this.LogInfo("Navigating to PaymentView without voucher");
           this.NavigationService?.Navigate(new PaymentView(_printAmount));
        }
     }
      catch (Exception navEx)
     {
this.LogError("Navigation to PaymentView failed", navEx);
       throw;
         }
            }
   catch (Exception ex)
   {
      this.LogError("Error in NextButton_Click", ex);
          MessageBox.Show($"Error navigating to payment page: {ex.Message}",
      "Navigation Error",
   MessageBoxButton.OK,
      MessageBoxImage.Error);

                // Re-enable button on error
    NextButton.IsEnabled = true;
        NextButton.Opacity = 1.0;
       this.LogInfo("Next button re-enabled after error");
        }

     e.Handled = true;
   }

  private void NextButton_TouchDown(object sender, TouchEventArgs e)
        {
        this.LogUserAction("ButtonTouched", "NextButton");
            e.Handled = true;
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
        this.LogUserAction("ButtonClicked", "BackButton");
 this.LogInfo("User navigating back from PrintingAmount");

            try
       {
  if (NavigationService != null && NavigationService.CanGoBack)
         {
        this.LogInfo("✅ Navigating back");
          NavigationService.GoBack();
        }
    else
       {
  this.LogWarning("Cannot navigate back - NavigationService unavailable or no back stack");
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

        private async Task LoadInitialPricingAsync()
    {
     this.LogInfo("🔄 Loading pricing from API...");

      try
   {
       var queryParams = new List<string> { "quantity=1" };

     if (!string.IsNullOrEmpty(_voucherCode))
  {
      queryParams.Add($"voucherCode={Uri.EscapeDataString(_voucherCode)}");
    }

    string apiUrl = $"{API_BASE_URL}/qris?{string.Join("&", queryParams)}";
          this.LogInfo($"API URL: {apiUrl}");

      var response = await _httpClient.PostAsync(apiUrl, null);
                this.LogInfo($"API response status: {response.StatusCode}");

                if (response.IsSuccessStatusCode)
                {
          var responseContent = await response.Content.ReadAsStringAsync();
         this.LogInfo($"📦 API response received ({responseContent.Length} characters)");

        var pricingData = JsonSerializer.Deserialize<PricingResponse>(responseContent,
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

 if (pricingData != null)
                    {
         _basePrice = pricingData.BasePrice;
       _additionalPrintPrice = pricingData.AdditionalPrintPrice;
           _discountInfo = pricingData.DiscountInfo;

        if (pricingData.VoucherDiscountValue.HasValue && pricingData.VoucherDiscountValue.Value > 0)
   {
        _voucherDiscountValue = pricingData.VoucherDiscountValue.Value;
             _voucherDiscountType = pricingData.VoucherDiscountType;

              this.LogInfo($"✅ Voucher loaded: Type={_voucherDiscountType}, Value={_voucherDiscountValue:N0}");
       if (!string.IsNullOrEmpty(_discountInfo))
     {
            this.LogInfo($"   Discount info: {_discountInfo}");
     }
  }
      else
    {
     this.LogInfo("No voucher discount applied");
            }

    _pricingLoaded = true;

            this.LogInfo($"✅ Pricing loaded successfully:");
   this.LogInfo($"   Base Price: Rp {_basePrice:N0}");
     this.LogInfo($"   Additional Print Price: Rp {_additionalPrintPrice:N0}");

         UpdateDisplayWithLocalCalculation();

     if (NextButton != null)
          {
       NextButton.IsEnabled = true;
  NextButton.Opacity = 1.0;
    this.LogInfo("✅ Next button enabled - pricing loaded");
             }
        return;
       }
            else
   {
    this.LogWarning("Pricing data deserialization returned null");
   }
      }
     else
        {
        var errorContent = await response.Content.ReadAsStringAsync();
  this.LogWarning($"API request failed: {response.StatusCode}");
             this.LogWarning($"Error response: {errorContent}");
              }
            }
         catch (HttpRequestException ex)
            {
     this.LogError("Network error loading pricing", ex);
            }
    catch (Exception ex)
          {
     this.LogError("Unexpected error loading pricing", ex);
         }

            // Fallback
          this.LogWarning("⚠️ Using fallback pricing configuration");
          _pricingLoaded = true;
 UpdateDisplayWithLocalCalculation();

            if (NextButton != null)
            {
   NextButton.IsEnabled = true;
           NextButton.Opacity = 1.0;
          this.LogInfo("✅ Next button enabled - using fallback pricing");
   }
        }

        private decimal CalculateFinalPrice()
        {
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
  if (!string.IsNullOrEmpty(_voucherCode) && _voucherDiscountValue > 0)
     {
                if (_voucherDiscountType == "percentage")
                {
       discountAmount = (originalPrice * _voucherDiscountValue) / 100;
    }
            else if (_voucherDiscountType == "fixed")
       {
      discountAmount = Math.Min(_voucherDiscountValue, originalPrice - 1);
    }
        }

            decimal finalPrice = originalPrice - discountAmount;
         if (finalPrice < 1) finalPrice = 1;

     this.LogInfo($"🧮 Price calculation for quantity {_printAmount}:");
 this.LogInfo($"   Original: Rp {originalPrice:N0}");
            if (discountAmount > 0)
          {
  this.LogInfo($"   Voucher discount: Rp {discountAmount:N0}");
       this.LogInfo($"   Final: Rp {finalPrice:N0}");
         }

            return finalPrice;
      }

        private void UpdateDisplayWithLocalCalculation()
{
    try
    {
  AmountText.Text = _printAmount.ToString();

   if (!_pricingLoaded)
       {
       LoadingPanel.Visibility = Visibility.Visible;
           PriceDisplayPanel.Visibility = Visibility.Collapsed;
    return;
   }

           LoadingPanel.Visibility = Visibility.Collapsed;
          PriceDisplayPanel.Visibility = Visibility.Visible;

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

     if (!string.IsNullOrEmpty(_voucherCode) && _voucherDiscountValue > 0)
    {
         if (_voucherDiscountType == "percentage")
 {
       discountAmount = (originalPrice * _voucherDiscountValue) / 100;
        }
               else if (_voucherDiscountType == "fixed")
                {
          discountAmount = Math.Min(_voucherDiscountValue, originalPrice - 1);
  }

            finalPrice = originalPrice - discountAmount;
        if (finalPrice < 1) finalPrice = 1;
       }

 var idCulture = new CultureInfo("id-ID");
    string formattedOriginal = originalPrice.ToString("N0", idCulture);
       string formattedFinal = finalPrice.ToString("N0", idCulture);
 string formattedDiscount = discountAmount.ToString("N0", idCulture);

          FinalPriceText.Text = $"Rp {formattedFinal}";

            bool hasDiscount = discountAmount > 0 && !string.IsNullOrEmpty(_voucherCode);

    if (hasDiscount)
        {
 OriginalPriceText.Text = $"Rp {formattedOriginal}";
          OriginalPriceText.Visibility = Visibility.Visible;
       this.LogInfo($"💰 Display updated - Qty={_printAmount}, Original=Rp {formattedOriginal}, Discount=Rp {formattedDiscount}, Final=Rp {formattedFinal}");
    }
   else
     {
             OriginalPriceText.Visibility = Visibility.Collapsed;
    this.LogInfo($"💰 Display updated - Qty={_printAmount}, Price=Rp {formattedFinal}");
     }
     }
  catch (Exception ex)
        {
      this.LogError("Error updating price display", ex);
          }
        }
    }
}
