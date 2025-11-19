using PhotoboothApp.Views;
using PhotoboothApp.Views.Idle;
using PhotoboothApp.Views.Payment;
using PhotoboothApp.Views.PrintingAmount;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;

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
            // ✅ Convert text to uppercase automatically
            if (VoucherTextBox.Text != VoucherTextBox.Text.ToUpper())
            {
                int selectionStart = VoucherTextBox.SelectionStart;
                VoucherTextBox.Text = VoucherTextBox.Text.ToUpper();
                VoucherTextBox.SelectionStart = selectionStart;
            }

            if (string.IsNullOrEmpty(VoucherTextBox.Text))
            {
                HintText.Visibility = Visibility.Visible;
            }
            else
            {
                HintText.Visibility = Visibility.Collapsed;
            }
        }

        // Handle TextBox got focus - show Windows touch keyboard
        private void VoucherTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            ShowTouchKeyboard();
        }

        // Show Windows on-screen touch keyboard using InputPane (no elevation required)
        private void ShowTouchKeyboard()
        {
            try
            {
                // Method 1: Try using InputPane API (Windows 10+)
                var inputPane = InputPaneInterop.GetForWindow(new System.Windows.Interop.WindowInteropHelper(Window.GetWindow(this)).Handle);
                inputPane?.TryShow();
            }
            catch
            {
                try
                {
                    // Method 2: Fallback to TabTip.exe without elevation
                    var processInfo = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c start tabtip.exe",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    Process.Start(processInfo);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to show touch keyboard: {ex.Message}");
                    // Silently fail - keyboard might not be available
                }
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

        // ✅ Touch event handler for Submit button
        private void SubmitButton_TouchDown(object sender, TouchEventArgs e)
        {
            // Create RoutedEventArgs for the Click handler
            var routedArgs = new RoutedEventArgs();
            SubmitButton_Click(sender, routedArgs); // Reuse click logic
            e.Handled = true; // Prevent double-firing
        }

        // ✅ NEW: Back button handler
        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate back to idle view
            if (NavigationService != null)
            {
                NavigationService.Navigate(new IdleView());
            }

            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Back button
        private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            BackButton_Click(sender, e); // Reuse click logic
            e.Handled = true; // Prevent double-firing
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
                    : $"Rp{discountValue} off";

                    Console.WriteLine($"✅ Voucher valid: {voucherCode} - {discountInfo}");

                    MessageBox.Show($"Voucher code is valid!\n\nDiscount: {discountInfo}",
                     "Voucher Accepted", MessageBoxButton.OK, MessageBoxImage.Information);

                    // Navigate to PrintingAmount
                    if (NavigationService != null)
                    {
                        NavigationService.Navigate(new PrintingAmount(_validatedVoucherCode));
                    }
                }
                else if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    MessageBox.Show("Invalid voucher code. Please check and try again.",
                        "Invalid Voucher", MessageBoxButton.OK, MessageBoxImage.Warning);
                    NavigationService.Navigate(new IdleView());
                }
                else
                {
                    MessageBox.Show($"Error validating voucher: {response.StatusCode}",
                   "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    NavigationService.Navigate(new IdleView());
                }
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show($"Network error: {ex.Message}\n\nPlease check if the backend is running.",
                 "Connection Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error",
                 MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    // InputPane interop for Windows 10+ touch keyboard (no elevation required)
    internal static class InputPaneInterop
    {
  [ComImport, Guid("75CF2C57-9195-4931-8332-F0B409E916AF")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
   internal interface IInputPaneInterop
    {
  void GetForWindow([In] IntPtr appWindow, [In] ref Guid riid, [Out, MarshalAs(UnmanagedType.IUnknown)] out object inputPane);
  }

        public static dynamic? GetForWindow(IntPtr hwnd)
      {
        try
     {
   var inputPaneGuid = new Guid("640885CF-4F89-4C2F-9B2F-7F0AE9BC38E7");
      var inputPaneType = Type.GetTypeFromCLSID(new Guid("4ce576fa-83dc-4f88-951c-9d0782b4e376"));
     if (inputPaneType == null) return null;

    var inputPaneInterop = Activator.CreateInstance(inputPaneType) as IInputPaneInterop;
     if (inputPaneInterop == null) return null;

       inputPaneInterop.GetForWindow(hwnd, ref inputPaneGuid, out var inputPane);
    return inputPane;
 }
        catch
         {
return null;
     }
   }
    }
}
