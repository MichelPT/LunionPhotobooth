using PhotoboothApp.Extensions;
using PhotoboothApp.Views.TimerAttention;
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

namespace PhotoboothApp.Views.Procedures
{
    /// <summary>
    /// Interaction logic for ProcedureView.xaml
    /// </summary>
    public partial class ProceduresView : Page
    {
        public ProceduresView()
        {
            InitializeComponent();
            this.Loaded += ProceduresView_Loaded;

            this.LogInfo("ProceduresView created");
        }

        private void ProceduresView_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📋 ProceduresView loading...");
            this.LogSessionEvent("PageLoaded", "ProceduresView");
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "NextButton");
            this.LogInfo("User proceeding from procedures to timer attention");

            try
            {
                if (this.NavigationService != null)
                {
                    this.LogInfo("Navigating to TimerAttentionView");
                    this.NavigationService.Navigate(new TimerAttentionView());
                }
                else
                {
                    this.LogWarning("NavigationService is null, cannot navigate");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Failed to navigate to TimerAttentionView", ex);
                MessageBox.Show($"Error navigating: {ex.Message}", "Navigation Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            e.Handled = true;
        }

        private void NextButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "NextButton");
            e.Handled = true;
        }
    }
}
