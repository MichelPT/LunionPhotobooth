using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input; // ✅ Added for TouchEventArgs
using LunionPhotobooth.Views.Voucher;
using PhotoboothApp.Views.PrintingAmount;

namespace PhotoboothApp.Views.Idle
{
    public partial class IdleView : Page
    {
        public IdleView()
        {
            InitializeComponent();
            this.Loaded += IdleView_Loaded;
        }

    // ✅ NEW: Reset session data when returning to idle
      private void IdleView_Loaded(object sender, RoutedEventArgs e)
  {
            // Reset all session data when returning to idle
        SessionManager.ResetSessionData();
       Console.WriteLine("🏠 Returned to Idle - Session data reset");
        }

        /// <summary>
        /// Event handler untuk tombol Start - navigasi ke PrintingAmount
        /// </summary>
      private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            var printingAmountPage = new PhotoboothApp.Views.PrintingAmount.PrintingAmount();

            if (this.NavigationService != null)
            {
             this.NavigationService.Navigate(printingAmountPage);
        }
            
            e.Handled = true; // ✅ Prevent event bubbling
        }

    // ✅ Touch event handler for Start button
     private void StartButton_TouchDown(object sender, TouchEventArgs e)
  {
            StartButton_Click(sender, e); // Reuse click logic
  e.Handled = true; // Prevent double-firing
        }

/// <summary>
        /// Event handler untuk tombol Use Voucher
        /// Anda bisa menambahkan logika untuk halaman voucher di sini
  /// </summary>
        private void UseVoucherButton_Click(object sender, RoutedEventArgs e)
{
        // Navigate to voucher page
  VoucherPage voucherPage = new VoucherPage();
       this.NavigationService?.Navigate(voucherPage);
            
  e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for Use Voucher button
        private void UseVoucherButton_TouchDown(object sender, TouchEventArgs e)
        {
         UseVoucherButton_Click(sender, e); // Reuse click logic
 e.Handled = true; // Prevent double-firing
        }
    }
}