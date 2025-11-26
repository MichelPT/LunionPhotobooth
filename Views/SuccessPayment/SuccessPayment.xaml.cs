using PhotoboothApp.Extensions;
using PhotoboothApp.Views.Procedures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

namespace PhotoboothApp.Views
{
    /// <summary>
    /// Interaction logic for SuccessPayment.xaml
    /// </summary>
    public partial class SuccessPayment : Page
    {
        public SuccessPayment()
        {
            InitializeComponent();
            this.Loaded += SuccessPayment_Loaded;

            this.LogInfo("SuccessPayment created");
        }

        private void SuccessPayment_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("✅ SuccessPayment loading...");
            this.LogSessionEvent("PageLoaded", "SuccessPayment");
            this.LogSessionEvent("PaymentSuccess", "User reached payment success page");
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "NextButton");
            this.LogInfo("User proceeding from payment success to procedures");

            try
            {
                if (this.NavigationService != null)
                {
                    this.LogInfo("Navigating to ProceduresView");
                    this.NavigationService.Navigate(new ProceduresView());
                }
                else
                {
                    this.LogWarning("NavigationService is null, cannot navigate");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Failed to navigate to ProceduresView", ex);
                MessageBox.Show($"Error navigating: {ex.Message}", "Navigation Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
