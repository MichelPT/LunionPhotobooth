using PhotoboothApp.Extensions;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
            
         this.LogInfo("IdleView created");
        }

        // ✅ Reset session data when returning to idle
        private void IdleView_Loaded(object sender, RoutedEventArgs e)
  {
            this.LogInfo("🏠 IdleView loading...");
    this.LogSessionEvent("PageLoaded", "IdleView");
            
     try
            {
                // Reset all session data when returning to idle
          SessionManager.ResetSessionData();
    this.LogInfo("✅ Session data reset - returned to Idle");
 }
  catch (Exception ex)
        {
            this.LogError("Failed to reset session data", ex);
     }
   }

     /// <summary>
        /// Event handler untuk tombol Start - navigasi ke PrintingAmount
        /// </summary>
      private void StartButton_Click(object sender, RoutedEventArgs e)
        {
       this.LogUserAction("ButtonClicked", "StartButton");
          this.LogInfo("User clicked Start button");
    
     try
    {
    var printingAmountPage = new PhotoboothApp.Views.PrintingAmount.PrintingAmount();

             if (this.NavigationService != null)
    {
     this.LogInfo("Navigating to PrintingAmount page");
        this.NavigationService.Navigate(printingAmountPage);
      }
      else
             {
           this.LogWarning("NavigationService is null, cannot navigate");
       }
       }
       catch (Exception ex)
      {
       this.LogError("Failed to navigate to PrintingAmount", ex);
        MessageBox.Show($"Error: {ex.Message}", "Navigation Error", MessageBoxButton.OK, MessageBoxImage.Error);
}
 
            e.Handled = true;
        }

        // ✅ Touch event handler for Start button
        private void StartButton_TouchDown(object sender, TouchEventArgs e)
      {
            this.LogUserAction("ButtonTouched", "StartButton");
    e.Handled = true;
        }

   /// <summary>
        /// Event handler untuk tombol Use Voucher
     /// </summary>
   private void UseVoucherButton_Click(object sender, RoutedEventArgs e)
        {
 this.LogUserAction("ButtonClicked", "UseVoucherButton");
            this.LogInfo("User clicked Use Voucher button");
       
            try
      {
       VoucherPage voucherPage = new VoucherPage();
     
     if (this.NavigationService != null)
            {
       this.LogInfo("Navigating to Voucher page");
   this.NavigationService.Navigate(voucherPage);
    }
          else
   {
    this.LogWarning("NavigationService is null, cannot navigate to Voucher");
            }
      }
            catch (Exception ex)
            {
    this.LogError("Failed to navigate to Voucher page", ex);
  MessageBox.Show($"Error: {ex.Message}", "Navigation Error", MessageBoxButton.OK, MessageBoxImage.Error);
         }
    
   e.Handled = true;
        }

        // ✅ Touch event handler for Use Voucher button
   private void UseVoucherButton_TouchDown(object sender, TouchEventArgs e)
        {
      this.LogUserAction("ButtonTouched", "UseVoucherButton");
    e.Handled = true;
    }
    }
}