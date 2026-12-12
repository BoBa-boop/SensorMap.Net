using CommunityToolkit.Mvvm.Input;
using HandyControl.Controls;
using HandyControl.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.Configuration;
using NLog;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Model;
using SensorMap.Properties;
using SensorMap.Services;
using SensorMap.Services.UpdateService;
using SensorMap.View;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Shapes;
using INavigation = SensorMap.Interfaces.INavigation;
using Path = System.IO.Path;

namespace SensorMap.ViewModel
{
    public class SettingsVM:ReactiveObject
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly IAppDbContextFactory dbContextFactory;
#if DEBUG
        private readonly Updater _updater = new(simulate: true) { SimulateFailure = true};
#else
private readonly Updater _updater = new();
#endif
        private INavigation nav;
        private IDataService _dataService;
        private IAuthorization _auth;
        private IJsonSerialization _json;
        private SettingsApp? settings;
        public int RecoveryCodesLeft => _auth.CountRecoveryCode();
        private string _backupPath = AppPaths.BackupDbPath;
        [Reactive]public SettingsApp? MySettings { get => settings; set => settings = value; }
        [Reactive] public string DbBackupPath { get =>  _backupPath;  set => this.RaiseAndSetIfChanged(ref _backupPath, value); }
        #region Updater
        public string VersionText => _updater.CurrentVersion is { } v ? $"Версия {v}" : "Версия: режим отладки";
        private bool isBusy;
        public bool IsBusy
        {
            get { return isBusy; }
            set => this.RaiseAndSetIfChanged(ref isBusy, value);
        }
        private int progress;
        public int Progress
        {
            get { return progress; }
            set => this.RaiseAndSetIfChanged(ref progress, value);
        }
        private string updStatus = string.Empty;

        [Reactive]public string UpdateStatus
        {
            get { return updStatus; }
            set => this.RaiseAndSetIfChanged(ref updStatus, value);
        }
        #endregion
        public SettingsVM(IAuthorization authorization,
            IJsonSerialization jsonSerialization, EditIdleService idle,
            IAppDbContextFactory appDb,INavigation _nav,IDataService data)
        {
            _auth = authorization;
            _dataService = data;
            nav = _nav;
            dbContextFactory = appDb;
            _json = jsonSerialization;

            if (Path.Exists(SettingsApp.SettingsPath)) MySettings = _json.ReadFromJsonFile<SettingsApp>(SettingsApp.SettingsPath);
            else 
            {
                MySettings = new SettingsApp();
                MySettings.MenuImages = new(new[] { "", "", "" });
                _json.WriteToJsonFile<SettingsApp>(SettingsApp.SettingsPath, MySettings);
            }
            CreateRecoveryCodes = new RelayCommand(() => 
            {
                _auth.GenerateRecoveryCodes();
                this.RaisePropertyChanged(nameof(RecoveryCodesLeft));
            });
            SaveSettings = new RelayCommand(() => 
            {
                try
                {
                    _json.WriteToJsonFile(SettingsApp.SettingsPath, MySettings);
                    idle.ApplySettings();
                    Growl.Success("Настройки сохранены");
                }
                catch(Exception ex)
                {
                    Growl.Error("Ошибка при сохранение!");
                    Logger.Error(ex.Message);
                }
            });
            CheckUpdateCommand = new RelayCommand(async () => await CheckForUpdates(askUser: true));
            CreateBackupDbPathCommand = new RelayCommand(() =>
            {
                FolderBrowserDialog folderBrowser = new FolderBrowserDialog();
                folderBrowser.Multiselect = false;
                folderBrowser.ShowDialog();
                if (!string.IsNullOrEmpty(folderBrowser.SelectedPath))
                {
                    Settings.Default.BackupDBPath = folderBrowser.SelectedPath;
                    DbBackupPath = folderBrowser.SelectedPath;
                    Settings.Default.Save();
                }
            });
            ChangePasswordCommand = new RelayCommand(() =>
            {
                _dataService.ActivateBlur = true;
                nav.ShowDialog<AuthorizationWindow, AuthVM>(AuthVM.AuthMode.ChangePassword);
                this.RaisePropertyChanged(nameof(RecoveryCodesLeft));
                _dataService.ActivateBlur = false;
            });
        }

        public ICommand CreateRecoveryCodes { get;private set; }
        public ICommand SaveSettings { get; }
        public ICommand CheckUpdateCommand { get; }
        public ICommand CreateBackupDbPathCommand { get; }
        public ICommand ChangePasswordCommand { get; }
        public async Task CheckForUpdates(bool askUser)
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                UpdateStatus = "Проверка обновления";
                if (!_updater.IsInstalled)
                {
                    UpdateStatus = "Обновление работают только в установленной версии";
                    return;
                }
                if (!await _updater.CheckAsync())
                {
                    UpdateStatus = "Установлена последняя версия";
                    return;
                }
                var question = $"Доступна новая версия {_updater.NewVersion}. Установить сейчас?";
                if (askUser && HandyControl.Controls.MessageBox.Show(question, "Обновление", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question)
                    != System.Windows.MessageBoxResult.Yes)
                {
                    UpdateStatus = $"Доступна новая версия {_updater.NewVersion}";
                    return;
                }
                UpdateStatus = "Скачивание...";
                bool status = await _updater.DownloadAsync(p => App.Current.Dispatcher.Invoke(() => Progress = p));
                if(status == false)
                {
                    UpdateStatus = "Не удалось скачать обновление";
                    return;
                }
                UpdateStatus = "Установка, приложение перезапуститься...";
                _updater.ApplyAndRestart();
            }
            catch (Exception ex)
            {
                UpdateStatus = "Не удалось проверить обновления";
                Logger.Error(ex,ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
