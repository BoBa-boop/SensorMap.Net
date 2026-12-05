using HandyControl.Controls;
using HandyControl.Data;
using SensorMap.Behaviors;
using SensorMap.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SensorMap.Services
{
    public class TempImage : ITempImage,IDisposable
    {
        private static readonly List<string> _pending = new();

        public void ShowImage(byte[] imageData, string title = "Просмотр")
        {
            if (imageData == null || imageData.Length == 0)
            {
                Growl.Warning("Изображение отсутствует");
                return;
            }

            RetryPending();   

            var path = Path.Combine(Path.GetTempPath(), $"img_{Guid.NewGuid():N}{GetExtension(imageData)}");
            File.WriteAllBytes(path, imageData);

            try
            {
                var browser = new HandyControl.Controls.ImageBrowser(new Uri(path)) { Title = title };
                browser.ShowDialog();
            }
            finally
            {
                TryDelete(path);
            }
        }

        public void ShowImage(ImageSource image, string title = "Просмотр") =>
            ShowImage(ConvertToByte(image), title);

        private void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
                _pending.Add(path);      // файл ещё занят, удалим позже
            }
            catch (UnauthorizedAccessException)
            {
                _pending.Add(path);
            }
        }

        private void RetryPending()
        {
            foreach (var p in _pending.ToList())
            {
                try
                {
                    if (File.Exists(p)) File.Delete(p);
                    _pending.Remove(p);
                }
                catch { }
            }
        }

        public void Cleanup() => RetryPending();
        private static string GetExtension(byte[] d) =>
            d.Length > 3 && d[0] == 0x89 && d[1] == 0x50 ? ".png" :
            d.Length > 2 && d[0] == 0xFF && d[1] == 0xD8 ? ".jpg" :
            d.Length > 1 && d[0] == 0x42 && d[1] == 0x4D ? ".bmp" : ".img";

        


        public void Dispose() => Cleanup();

        public ImageSource CreateImageFromBytes(byte[] imageData)
        {
            if (imageData == null || imageData.Length == 0) return null;

            using (var stream = new MemoryStream(imageData))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }

        public bool IsImage(byte[] imageData)
        {
            try
            {
                using (var ms = new MemoryStream(imageData))
                {
                    var img = System.Drawing.Image.FromStream(ms);
                    if (img != null)
                        return true;
                    else throw new Exception();
                }
            }
            catch
            {
                Growl.Error(
                    new GrowlInfo
                    {
                        Message = "Файл не является изображением",
                        CancelStr = "Ignore",
                        ShowDateTime = false,
                        WaitTime = 2
                    });
                return false;
            }
        
        }

        public byte[] OpenImageDialog()
        {
            OpenFileDialog fileDialog = new OpenFileDialog();
            fileDialog.Filter = "Файлы рисунков (*.bmp, *.jpg, *.png, *.jpeg)|*.bmp;*.jpg;*.png;*.jpeg|Все файлы (*.*)|*.*";
            fileDialog.ShowDialog();
            if (string.IsNullOrEmpty(fileDialog.FileName)) return Array.Empty<byte>();
            byte[] file = File.ReadAllBytes(fileDialog.FileName);
            if(!IsImage(file)) return Array.Empty<byte>();
            return file;
        }

        public byte[] ConvertToByte(ImageSource image)
        {
            if(image is BitmapSource source)
            {                 
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(source));
                using(var stream = new MemoryStream())
                {
                    encoder.Save(stream);
                    return stream.ToArray();
                }
                
            }
            return Array.Empty<byte>();
            
        }
        public void OpenFullScreen(ImageSource image)
        {
            var viewer = new CustomImageBrowser(image) { Title = "Просмотр" };

            // Показываем как модальное окно текущего приложения
            viewer.ShowDialog();
        }
    }
}
