using HandyControl.Controls;
using ReactiveUI;
using SensorMap.Interfaces;
using SensorMap.Model;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace SensorMap.Services
{
    public sealed class EditIdleService
    {
        private static readonly TimeSpan[] IdleSteps =
            {
            TimeSpan.FromMinutes(5), 
            TimeSpan.FromMinutes(15),
            TimeSpan.FromMinutes(30),
            };

        private bool _enabled = true;
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        private static TimeSpan SystemIdle()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime));
        }

        private static readonly TimeSpan WarnBefore = TimeSpan.FromSeconds(30);

        private readonly IDataService _data;
        private readonly IJsonSerialization _json;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
        private TimeSpan _timeout;

        public EditIdleService(IDataService data, IJsonSerialization json)
        {
            _data = data;
            _json = json;

            _timer.Tick += OnTick;
            _data.WhenAnyValue(x => x.IsEditMode).Subscribe(_ => ApplySettings());
        }
        /// <summary>Перечитывает настройки и запускает/останавливает таймер.
        /// Вызывать при входе в редактор и после изменения настроек.</summary>
        public void ApplySettings()
        {
            ReadSettings();

            if (_data.IsEditMode && _enabled) _timer.Start();
            else _timer.Stop();
        }
        private void ReadSettings()
        {
            _enabled = true;
            _timeout = IdleSteps[0];
            try
            {
                if (!Path.Exists(SettingsApp.SettingsPath)) return;
                var s = _json.ReadFromJsonFile<SettingsApp>(SettingsApp.SettingsPath);
                if (s == null) return;

                _enabled = !s.NoTimeOut;
                _timeout = IdleSteps[Math.Clamp(s.IndexTimeOut, 0, IdleSteps.Length - 1)];
            }
            catch { }
        }
        

        private void OnTick(object? sender, EventArgs e)
        {
            if (!_enabled || !_data.IsEditMode) { _timer.Stop(); return; }
            if (!_data.IsEditMode) { _timer.Stop(); return; }

            var remaining = _timeout - SystemIdle();

            if (remaining <= TimeSpan.Zero)
            {
                _timer.Stop();
                _data.IsEditMode = false; 
                Growl.Info("Режим редактирования отключён из-за бездействия.");
            }
        }
    }
}
