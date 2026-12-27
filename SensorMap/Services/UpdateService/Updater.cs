using HandyControl.Controls;
using Velopack;
using Velopack.Sources;

namespace SensorMap.Services.UpdateService
{
    internal class Updater
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private const string RepoURL = "https://github.com/BoBa-boop/SensorMap.Net";
        private readonly UpdateManager _mgr = new UpdateManager(new GithubSource(RepoURL,accessToken:null,prerelease:false));
        private readonly bool _simulate;
        private UpdateInfo? _info;

        public bool IsInstalled => _simulate || _mgr.IsInstalled;
        public string? CurrentVersion => _simulate ? "0.0.0-debug" : _mgr.CurrentVersion?.ToString();
        public string? NewVersion => _simulate ? "9.9.9-debug" : _info?.TargetFullRelease.Version.ToString();

        public async Task<bool> CheckAsync()
        {
            if (_simulate)
            {
                await Task.Delay(1500);          // имитация запроса к GitHub
                return true;
            }
            try
            {
                if (!_mgr.IsInstalled) return false;
                _info = await _mgr.CheckForUpdatesAsync();
                return _info != null;
            }
            catch(Exception ex)
            {
                Logger.Error(ex.Message);
                Growl.Error("Возникла ошибка при проверки наличия обновлений");
                return false;
            }
        }
        public async Task<bool> DownloadAsync(Action<int>? progress = null)
        {
            if (_simulate)
            {
                for (int p = 0; p <= 70; p += 5)
                {
                    await Task.Delay(150);       // ~3 секунды
                    if (SimulateFailure && p >= 60)
                    {
                        Growl.Error("[DEBUG] Имитация ошибки загрузки");
                        return false;
                    }
                    progress?.Invoke(p);
                }
                return true;
            }
            try
            {
                if (_info == null) return false;
                await _mgr.DownloadUpdatesAsync(_info, progress);
                return true;
            }
            catch(Exception ex)
            {
                Growl.Error("Возникла ошибка при загрузки обновлений");
                Logger.Error(ex.Message);
                return false;
            }
        }

        public void ApplyAndRestart()
        {
            if (_simulate)
            {
                Growl.Info("[DEBUG] Установка обновления и перезапуск");
                return;
            }
            try
            {
                if (_info == null) return;
                _mgr.ApplyUpdatesAndRestart(_info);
            }
            catch(Exception ex)
            {
                Growl.Error("Возникла ошибка при установки обновлений");
                Logger.Error(ex.Message);
            }
        }

        public Updater(bool simulate = false)
        {
#if DEBUG
            // симуляция только если приложение не установлено
            //_simulate = simulate && !_mgr.IsInstalled;
#endif
        }
        /// <summary>В DEBUG: true - скачивание завершится ошибкой (проверка сценария сбоя)</summary>
        public bool SimulateFailure { get; set; }
    }
}
