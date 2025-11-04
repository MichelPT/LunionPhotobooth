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
        }
        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigasi ke halaman pemilihan frame
            this.NavigationService?.Navigate(new TimerAttentionView());
        }
    }
}
