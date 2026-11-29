using HandyControl.Controls;
using HandyControl.Data;
using SensorMap.Behaviors;
using SensorMap.CustomControls;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Model;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Button = System.Windows.Controls.Button;
using UserControl = System.Windows.Controls.UserControl;

namespace SensorMap.View
{
    /// <summary>
    /// Логика взаимодействия для test.xaml
    /// </summary>
    public partial class SensorAddInfo : UserControl
    {

        public SensorAddInfo()
        {
            InitializeComponent();
        }

        private void Button_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                var sensor = button.DataContext as SensorAssignments;
                var image = sensor?.Image;
                ImageViewerCustom.Show(sensor.Image,"Реальное расположение");
            }
        }
        
    }
}
