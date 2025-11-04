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
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigasi ke halaman pemilihan frame
            this.NavigationService?.Navigate(new ProceduresView());
        }
    }
}
