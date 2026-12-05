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
    /// Логика взаимодействия для DeviceInfo.xaml
    /// </summary>
    public partial class DeviceInfo : UserControl
    {
        public DeviceInfo()
        {
            InitializeComponent();
        }
        private void Button_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                var device = button.DataContext as DeviceAssignment;
                var image = device?.Image;
                ImageViewerCustom.Show(device.Image, "Реальное расположение");
            }
        }
        
    }
}
