using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.CustomControls;
using System.ComponentModel.DataAnnotations.Schema;
using System.Net;
using System.Windows;
using System.Windows.Controls;

namespace SensorMap.Model
{
    public class DeviceAssignment:MapObject
    {
        private Device? _device;
        private string _address = string.Empty;

        public virtual int DeviceId { get; set; }

        [Reactive]
        public virtual Device? Device
        {
            get => _device;
            set
            {
                if (_device != value)
                {
                    this.RaiseAndSetIfChanged(ref _device, value);
                    DeviceId = value?.Id ?? 0;
                }
            }
        }
        [Reactive]
        public string Address
        {
            get => _address;
            set => this.RaiseAndSetIfChanged(ref _address, value);
        }
        public override object Clone()
        {
            return new DeviceAssignment
            {
                Id = Id,
                DeviceId = DeviceId,
                Device = Device,
                MechanismId = MechanismId,
                Mechanism = Mechanism,
                Description = Description,
                X = X,
                Y = Y,
                AngleRotate = AngleRotate,
                Width = Width,
                Height = Height,
                Image = Image,
                Address = Address,
                IsModified = IsModified
            };
        }

        public override UIElement FindInCanvas(Canvas canvas)
        {
            return canvas.Children.OfType<CustomDevice>()
                .FirstOrDefault(s => s.DeviceData.Id == this.Id);
        }
    }
}
