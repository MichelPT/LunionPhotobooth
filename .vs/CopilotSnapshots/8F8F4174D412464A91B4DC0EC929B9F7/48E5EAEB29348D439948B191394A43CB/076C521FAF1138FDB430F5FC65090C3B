using PhotoboothApp.Views;
using PhotoboothApp.Views.Payment;
using PhotoboothApp.Views.PrintingAmount;
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace LunionPhotobooth.Views.Voucher
{
    /// <summary>
    /// Interaction logic for VoucherPage.xaml
    /// </summary>
    public partial class VoucherPage : Page
    {
        private static readonly HttpClient client = new HttpClient();
        private string? _validatedVoucherCode = null;
   
        public VoucherPage()
        {
        InitializeComponent();
    }

     // Handle TextBox text changed to show/hide hint text
        private void VoucherTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(VoucherTextBox.Text))
     {
  HintText.Visibility = Visibility.Visible;
   }
     else
      {
         HintText.Visibility = Visibility.Collapsed;
            }
        }

        // Handle submit button click
     private async void SubmitButton_Click(object sender, RoutedEventArgs e)
        {
  string voucherCode = VoucherTextBox.Text?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(voucherCode))
   {
        MessageBox.Show("Please enter a voucher code.", "Voucher Required",
        MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SubmitButton.IsEnabled = false;

      try
            {
    await ValidateVoucher(voucherCode);
      }
      finally
         {
            SubmitButton.IsEnabled = true;
       }
        }

        private async Task ValidateVoucher(string voucherCode)
        {
            // Validate voucher with backend
            string validateUrl = $"http://localhost:5000/api/vouchers/{Uri.EscapeDataString(voucherCode)}";

            try
 {
         var response = await client.GetAsync(validateUrl);

 if (response.IsSuccessStatusCode)
           {
    var responseBody = await response.Content.ReadAsStringAsync();
 using var jsonDoc = JsonDocument.Parse(responseBody);
    var root = jsonDoc.RootElement;

          // Check if expired
         if (root.TryGetProperty("expiry_date", out var expiryElement))
                    {
      var expiryStr = expiryElement.GetString();
      if (!string.IsNullOrEmpty(expiryStr))
  {
         var expiryDate = DateTime.Parse(expiryStr);
       if (expiryDate < DateTime.UtcNow)
    {
       MessageBox.Show("This voucher has expired.", "Invalid Voucher",
          MessageBoxButton.OK, MessageBoxImage.Warning);
          return;
                }
     }
        }

     // Voucher is valid
       _validatedVoucherCode = voucherCode;

         // Log voucher info to console
          var discountType = root.GetProperty("discount_type").GetString();
             var discountValue = root.GetProperty("discount_value").GetDecimal();
             string discountInfo = discountType?.ToLower() == "percentage"
      ? $"{discountValue}% off"
   : $"Rp {discountValue:N0} off";

   Console.WriteLine($"✓ Voucher '{voucherCode}' is valid! {discountInfo}");

VoucherTextBox.IsEnabled = false;
        SubmitButton.IsEnabled = false;

          // Navigate directly to PrintingAmount page without showing dialog
                    this.NavigationService?.Navigate(new PrintingAmount(_validatedVoucherCode));
             }
  else
         {
         MessageBox.Show("Invalid voucher code.", "Invalid Voucher",
         MessageBoxButton.OK, MessageBoxImage.Warning);
      }
            }
 catch (Exception ex)
    {
       MessageBox.Show($"Error validating voucher: {ex.Message}",
       "Error", MessageBoxButton.OK, MessageBoxImage.Error);
  }
        }
    }
}
