using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

namespace SensorMap.Interfaces
{
    public interface ITempImage
    {
        ImageSource CreateImageFromBytes(byte[] imageData);
        bool IsImage(byte[] imageData);
        byte[] OpenImageDialog();
        void ShowImage(byte[] imageData, string title = "Просмотр");
        void ShowImage(ImageSource imageData, string title = "Просмотр");
        public void Cleanup();
        public byte[] ConvertToByte(ImageSource image);
        void OpenFullScreen(ImageSource path);
    }
}
