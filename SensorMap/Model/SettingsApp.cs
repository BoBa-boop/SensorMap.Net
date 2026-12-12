using Newtonsoft.Json;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.Model
{
    public class SettingsApp:ReactiveObject
    {
        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), // %APPDATA%\Roaming
                "SensorMap"
);

        public static readonly string SettingsPath = Path.Combine(SettingsDir, "SettingsApp.json");
        private ObservableCollection<string> menuImg = new();
        private bool _noTimeOut;
        private int _indexTimeOut;
        private bool _isNeedCheckDb = true;
        
        [JsonProperty("Версия приложения")]
        public string? AppVersion { get; set; }
        [Reactive]
		[JsonProperty("Картинки меню")]
		public ObservableCollection<string> MenuImages
		{
			get { return menuImg; }
			set { menuImg = value; }
		}

        [JsonProperty("Отключить тайм-аут")]
        [Reactive] public bool NoTimeOut { get => _noTimeOut; set => this.RaiseAndSetIfChanged(ref _noTimeOut, value); }
        [JsonProperty("Время тайм-аута")]
        [Reactive] public int IndexTimeOut { get => _indexTimeOut; set => this.RaiseAndSetIfChanged(ref _indexTimeOut, value); }
        [JsonProperty("Проверка БД при запуске")]
        [Reactive] public bool IsNeedCheckDb { get => _isNeedCheckDb; set => this.RaiseAndSetIfChanged(ref _isNeedCheckDb, value); }
    }
}
