using PhotoboothApp.Extensions;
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
            this.Loaded += VoucherPage_Loaded;

            this.LogInfo("VoucherPage created");
        }

        private void VoucherPage_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📝 VoucherPage loading...");
            this.LogSessionEvent("PageLoaded", "VoucherPage");
        }

        // Handle TextBox text changed to show/hide hint text
        private void VoucherTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Convert text to uppercase automatically
            if (VoucherTextBox.Text != VoucherTextBox.Text.ToUpper())
            {
                int selectionStart = VoucherTextBox.SelectionStart;
                VoucherTextBox.Text = VoucherTextBox.Text.ToUpper();
                VoucherTextBox.SelectionStart = selectionStart;
            }

            // Reset hint text to normal when user types
            if (string.IsNullOrEmpty(VoucherTextBox.Text))
            {
                HintText.Visibility = Visibility.Visible;
                HintText.Text = "Enter Voucher Code";
                HintText.Foreground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FFAFAFAF"));
            }
            else
            {
                HintText.Visibility = Visibility.Collapsed;
            }
        }

        // Handle TextBox got focus - show Windows touch keyboard
        private void VoucherTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            this.LogInfo("Voucher text box focused - showing touch keyboard");
            ShowTouchKeyboard();
        }

        // Show Windows on-screen touch keyboard using InputPane (no elevation required)
        private void ShowTouchKeyboard()
        {
            try
            {
                // Method 1: Try using InputPane API (Windows 10+)
                var inputPane = InputPaneInterop.GetForWindow(new System.Windows.Interop.WindowInteropHelper(Window.GetWindow(this)).Handle);
                if (inputPane != null)
                {
                    inputPane.TryShow();
                    this.LogInfo("✅ Touch keyboard shown via InputPane");
                }
                else
                {
                    throw new Exception("InputPane not available");
                }
            }
            catch (Exception ex)
            {
                this.LogWarning($"InputPane method failed: {ex.Message}, trying fallback");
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
                    this.LogInfo("✅ Touch keyboard shown via TabTip.exe");
                }
                catch (Exception ex2)
                {
                    this.LogWarning($"Failed to show touch keyboard: {ex2.Message}");
                }
            }
        }

        // Handle submit button click
        private async void SubmitButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "SubmitButton");

            string voucherCode = VoucherTextBox.Text?.Trim() ?? "";
            this.LogInfo($"User attempting to validate voucher: {(string.IsNullOrWhiteSpace(voucherCode) ? "(empty)" : voucherCode)}");

            if (string.IsNullOrWhiteSpace(voucherCode))
            {
                this.LogWarning("Voucher code is empty");
                ShowInlineError("Please enter a voucher code");
                return;
            }

            SubmitButton.IsEnabled = false;
            this.LogInfo("Submit button disabled during validation");

            try
            {
                await ValidateVoucher(voucherCode);
            }
            catch (Exception ex)
            {
                this.LogError("Unexpected error during voucher validation", ex);
            }
            finally
            {
                SubmitButton.IsEnabled = true;
                this.LogInfo("Submit button re-enabled");
            }
        }

        // Touch event handler for Submit button
        private void SubmitButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "SubmitButton");
            e.Handled = true;
        }

        // Back button handler
        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "BackButton");
            this.LogInfo("User navigating back to Idle from Voucher page");

            try
            {
                if (NavigationService != null)
                {
                    NavigationService.Navigate(new IdleView());
                    this.LogInfo("✅ Navigated back to IdleView");
                }
                else
                {
                    this.LogWarning("NavigationService is null, cannot navigate back");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Failed to navigate back to IdleView", ex);
            }

            e.Handled = true;
        }

        // Touch event handler for Back button
        private void BackButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "BackButton");
            e.Handled = true;
        }

        // Show inline error message in hint text
        private void ShowInlineError(string errorMessage)
        {
            VoucherTextBox.Text = "";
            HintText.Text = errorMessage;
            HintText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red);
            HintText.Visibility = Visibility.Visible;

            this.LogWarning($"Showing inline error: {errorMessage}");
        }

        private async Task ValidateVoucher(string voucherCode)
        {
            this.LogInfo($"Validating voucher code: {voucherCode}");

            string validateUrl = $"http://localhost:5000/api/vouchers/{Uri.EscapeDataString(voucherCode)}";
            this.LogInfo($"Voucher validation URL: {validateUrl}");

            try
            {
                var response = await client.GetAsync(validateUrl);
                this.LogInfo($"Voucher validation response status: {response.StatusCode}");

                if (response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync();
                    this.LogInfo($"Voucher validation response received");

                    using var jsonDoc = JsonDocument.Parse(responseBody);
                    var root = jsonDoc.RootElement;

                    // Check if expired
                    if (root.TryGetProperty("expiry_date", out var expiryElement))
                    {
                        var expiryStr = expiryElement.GetString();
                        if (!string.IsNullOrEmpty(expiryStr))
                        {
                            var expiryDate = DateTime.Parse(expiryStr);
                            this.LogInfo($"Voucher expiry date: {expiryDate:yyyy-MM-dd}");

                            if (expiryDate < DateTime.UtcNow)
                            {
                                this.LogWarning($"Voucher expired: {voucherCode} (expired on {expiryDate:yyyy-MM-dd})");
                                ShowInlineError("INVALID CODE");
                                return;
                            }
                        }
                    }

                    // Voucher is valid
                    _validatedVoucherCode = voucherCode;

                    // Log voucher info
                    var discountType = root.GetProperty("discount_type").GetString();
                    var discountValue = root.GetProperty("discount_value").GetDecimal();
                    string discountInfo = discountType?.ToLower() == "percentage"
                    ? $"{discountValue}% off"
                    : $"Rp{discountValue} off";

                    this.LogInfo($"✅ Voucher valid: {voucherCode} - {discountInfo}");
                    this.LogSessionEvent("VoucherValidated", $"Code: {voucherCode}, Discount: {discountInfo}");

                    // Navigate to PrintingAmount
                    try
                    {
                        if (NavigationService != null)
                        {
                            this.LogInfo("Navigating to PrintingAmount with validated voucher");
                            NavigationService.Navigate(new PrintingAmount(_validatedVoucherCode));
                        }
                        else
                        {
                            this.LogWarning("NavigationService is null after voucher validation");
                        }
                    }
                    catch (Exception ex)
                    {
                        this.LogError("Failed to navigate to PrintingAmount", ex);
                    }
                }
                else if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    this.LogWarning($"Voucher not found: {voucherCode}");
                    ShowInlineError("INVALID CODE");
                }
                else
                {
                    this.LogWarning($"Voucher validation failed with status: {response.StatusCode}");
                    ShowInlineError("INVALID CODE");
                }
            }
            catch (HttpRequestException ex)
            {
                this.LogError($"Network error during voucher validation", ex);
                ShowInlineError("Network Error - Check Backend");
            }
            catch (Exception ex)
            {
                this.LogError($"Unexpected error during voucher validation", ex);
                ShowInlineError("INVALID CODE");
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
