using Newtonsoft.Json;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SensorMap.Model
{
    /// <summary>
    /// Описывает оборудование
    /// </summary>
    public class Mechanism : ReactiveObject, ICloneable
    {
        private bool _isModified;
        private string _name = string.Empty;
        private byte[]? _image;
        private Device? _device;
        private Sector? sector;
        private ObservableCollection<HelpfulFile>? files = new ObservableCollection<HelpfulFile>();

        [Key] public int Id { get; set; }
        [MaxLength(250)]
        [Reactive] public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    this.RaiseAndSetIfChanged(ref _name, value);
                }
            }
        }
        [Reactive] public byte[]? Image
        {
            get => _image;
            set
            {
                if (_image != value)
                {
                    this.RaiseAndSetIfChanged(ref _image, value);
                }
            }
        }
        [Reactive] public virtual Sector? Sector 
        {
            get => sector;
            set
            {
                if (value!=null && sector!=value)
                {
                    this.RaiseAndSetIfChanged(ref sector, value);
                    SectorID = sector!.Id;
                }
            }
        }
        [Reactive] public virtual Device? Device 
        {
            get => _device;
            set
            {
                this.RaiseAndSetIfChanged(ref _device, value);
                if(value!=null)
                {
                    DeviceID = _device!.Id;
                }
            }
        }

        public virtual ObservableCollection<MapObject>? MapObjects { get; set; } = new();
        public virtual ObservableCollection<HelpfulFile>? Files { get => files; set => files = value; }
        public virtual int SectorID { get; set; }
        public virtual int? DeviceID { get; set; }


        [NotMapped] public bool IsModified
        {
            get => _isModified;
            set => this.RaiseAndSetIfChanged(ref _isModified, value);
        }
        public object Clone()
        {
            return new Mechanism()
            {
                Id=Id,
                Name=Name,
                Image = Image,
                SectorID = SectorID,
                Sector = Sector,
                DeviceID = DeviceID,
                Device = Device,
                MapObjects = new(MapObjects),
                Protocol = Protocol,
                Host = Host,
                ConnectionParametersJson = ConnectionParametersJson,
                Files = Files
            };
        }
        #region PLC_Connection
        private string? _connectionParametersJson;
        private string? _protocol;
        private string? _host;
        public string? Protocol
        {
            get => _protocol;
            set => this.RaiseAndSetIfChanged(ref _protocol, value);
        }
        public string? Host
        {
            get => _host;
            set => this.RaiseAndSetIfChanged(ref _host, value);
        }
        public string? ConnectionParametersJson
        {
            get => _connectionParametersJson;
            set => this.RaiseAndSetIfChanged(ref _connectionParametersJson, value);
        }

        [NotMapped]
        public IReadOnlyDictionary<string, string> ConnectionParameters
        {
            get
            {
                var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (string.IsNullOrWhiteSpace(_connectionParametersJson)) return result;
                try
                {
                    var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(_connectionParametersJson);
                    if (parsed is not null)
                        foreach (var pair in parsed) result[pair.Key] = pair.Value;
                }
                catch (JsonException)
                {

                }
                return result;
            }
        }

        public void SetConnectionParameter(string name, string? value)
        {
            var dict = new Dictionary<string, string>(ConnectionParameters, StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(value)) dict.Remove(name);
            else dict[name] = value.Trim();

            ConnectionParametersJson = dict.Count == 0 ? null : JsonConvert.SerializeObject(dict);
        }
        [NotMapped]
        public string? CpuType
        {
            get => ConnectionParameters.GetValueOrDefault("CpuType");
            set { SetConnectionParameter("CpuType", value); this.RaisePropertyChanged(); }
        }
        [NotMapped]
        public string? Rack
        {
            get => ConnectionParameters.GetValueOrDefault("Rack");
            set { SetConnectionParameter("Rack", value); this.RaisePropertyChanged(); }
        }
        [NotMapped]
        public string? Slot
        {
            get => ConnectionParameters.GetValueOrDefault("Slot");
            set { SetConnectionParameter("Slot", value); this.RaisePropertyChanged(); }
        }
        #endregion
    }
}
